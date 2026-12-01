using System.Text.Json;
using Materials.Catalog.Application.Availability;
using Materials.Catalog.Application.Features.Reading;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Availability;

/// <summary>
/// Wersje dostępne dla innych kontekstów nad modelem odczytu katalogu. Wersja „dostępna” to wersja nieusuniętego materiału
/// (kursu) w stanie <c>published</c> albo <c>withdrawn</c> z niepustym <c>PublishedAt</c>.
/// </summary>
internal sealed class AvailableVersions(CatalogDbContext db) : IAvailableVersions
{
    /// <summary>Jedno zapytanie (bez treści wersji); kolekcje quizów i experience są małe, więc bez dzielenia zapytania.</summary>
    public async Task<IReadOnlyList<AvailableContentVersion>> ContentVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
    {
        if (versionIds.Count == 0)
            return [];

        var ids = versionIds.Distinct().ToList();
        var rows = await AvailableContentVersions()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new
            {
                v.ContentId, v.Id, v.Language, v.CompletionPercent, v.CompletionMinSec,
                Quizzes = v.References
                    .Where(r => r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
                    .Select(r => r.ExternalId!.Value).ToList(),
                Experiences = v.Experiences.Select(e => e.ExperienceCode).ToList(),
            })
            .AsSingleQuery()
            .ToListAsync(ct);

        return [.. rows.Select(row => new AvailableContentVersion(row.ContentId, row.Id, row.Language, row.CompletionPercent,
            row.CompletionMinSec, [.. row.Quizzes.Distinct()], row.Experiences))];
    }

    public async Task<IReadOnlyList<AvailableChecklistItem>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        var body = await AvailableContentVersions().Where(v => v.Id == versionId).Select(v => v.BodyJson).SingleOrDefaultAsync(ct);
        return body is null ? [] : ChecklistItems(body);
    }

    public async Task<IReadOnlyList<string>?> ContentExperiencesAsync(Guid contentId, CancellationToken ct)
    {
        var experiences = await AvailableContentVersions()
            .Where(v => v.ContentId == contentId)
            .Select(v => v.Experiences.Select(e => e.ExperienceCode).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0 ? null : [.. experiences.SelectMany(codes => codes).Distinct(StringComparer.Ordinal)];
    }

    public async Task<IReadOnlyList<AvailableCourseVersion>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        if (courseVersionIds.Count == 0)
            return [];

        var ids = courseVersionIds.Distinct().ToList();
        var rows = await db.CourseVersions.AsNoTracking()
            .Where(v => ids.Contains(v.Id) && !v.Course.IsDeleted
                        && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)))
            .Select(v => new
            {
                v.CourseId, v.Id, v.Language,
                Lessons = v.Modules
                    .SelectMany(m => m.Lessons.Select(l => new { l.Id, l.ContentId, ModuleOrder = m.Order, l.Order }))
                    .ToList(),
                Experiences = v.Experiences.Select(e => e.ExperienceCode).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        return [.. rows.Select(row => new AvailableCourseVersion(row.CourseId, row.Id, row.Language,
            [.. row.Lessons.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonRef(l.Id, l.ContentId))],
            row.Experiences))];
    }

    /// <summary>Wersje nieusuniętych materiałów, które są albo były opublikowane.</summary>
    private IQueryable<ContentVersion> AvailableContentVersions()
        => db.ContentVersions.AsNoTracking()
            .Where(v => !v.Content.IsDeleted
                        && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)));

    /// <summary>
    /// Pozycje bloków <c>checklist</c> z <c>BodyJson</c> (także zagnieżdżonych). Katalog nie ma dla nich tabeli; JSON
    /// jest czytany ostrożnie: niepoprawny dokument albo blok o innym kształcie daje pustą listę / jest pomijany.
    /// </summary>
    internal static IReadOnlyList<AvailableChecklistItem> ChecklistItems(string bodyJson)
    {
        try
        {
            using var document = JsonDocument.Parse(bodyJson);
            var items = new List<AvailableChecklistItem>();
            Collect(document.RootElement, items);
            return [.. items.Distinct()];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void Collect(JsonElement element, List<AvailableChecklistItem> items)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (IsString(element, "type", out var type) && type == "checklist"
                    && IsString(element, "id", out var blockId)
                    && element.TryGetProperty("items", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in list.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object && IsString(item, "id", out var itemId))
                            items.Add(new AvailableChecklistItem(blockId, itemId));
                    }
                }

                foreach (var property in element.EnumerateObject())
                    Collect(property.Value, items);
                break;
            case JsonValueKind.Array:
                foreach (var child in element.EnumerateArray())
                    Collect(child, items);
                break;
        }
    }

    private static bool IsString(JsonElement element, string name, out string value)
    {
        value = element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString()! : string.Empty;
        return value.Length > 0;
    }
}
