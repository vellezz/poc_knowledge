using System.Text.Json;
using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.CatalogView;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.ContextMap;

/// <summary>
/// Implementacja portu Aktywności nad danymi Katalogu (host zna oba moduły; moduły nie znają siebie nawzajem).
/// Wersja „dostępna” to wersja nieusuniętego materiału (kursu) w stanie <c>published</c> albo <c>withdrawn</c>
/// z niepustym <c>PublishedAt</c> — czyli opublikowana teraz albo kiedyś (np. zastąpiona nowszą).
/// </summary>
internal sealed class CatalogFacts(CatalogDbContext db) : ICatalogFacts
{
    /// <summary>Jedno zapytanie (bez treści wersji); kolekcje quizów i experience są małe, więc bez dzielenia zapytania.</summary>
    public async Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct)
        => (await VersionsAsync([versionId], ct)).GetValueOrDefault(versionId);

    public async Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => versionIds.Count == 0 ? new Dictionary<Guid, VersionFacts>() : await VersionsAsync([.. versionIds.Distinct()], ct);

    private async Task<Dictionary<Guid, VersionFacts>> VersionsAsync(List<Guid> versionIds, CancellationToken ct)
    {
        var rows = await AvailableVersions()
            .Where(v => versionIds.Contains(v.Id))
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

        return rows.ToDictionary(row => row.Id, row => new VersionFacts(row.ContentId, row.Id, row.Language, row.CompletionPercent,
            row.CompletionMinSec, [.. row.Quizzes.Distinct()], row.Experiences));
    }

    public async Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        var body = await AvailableVersions().Where(v => v.Id == versionId).Select(v => v.BodyJson).SingleOrDefaultAsync(ct);
        return body is null ? [] : ChecklistItems(body);
    }

    /// <summary>Wersje nieusuniętych materiałów, które są albo były opublikowane.</summary>
    private IQueryable<ContentVersion> AvailableVersions()
        => db.ContentVersions.AsNoTracking()
            .Where(v => !v.Content.IsDeleted
                        && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)));

    public async Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct)
    {
        var experiences = await AvailableVersions()
            .Where(v => v.ContentId == contentId)
            .Select(v => v.Experiences.Select(e => e.ExperienceCode).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0
            ? null
            : new ContentFacts(contentId, [.. experiences.SelectMany(codes => codes).Distinct(StringComparer.Ordinal)]);
    }

    public async Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
        => (await CourseVersionsAsync([courseVersionId], ct)).GetValueOrDefault(courseVersionId);

    public async Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => courseVersionIds.Count == 0 ? new Dictionary<Guid, CourseFacts>() : await CourseVersionsAsync([.. courseVersionIds.Distinct()], ct);

    private async Task<Dictionary<Guid, CourseFacts>> CourseVersionsAsync(List<Guid> courseVersionIds, CancellationToken ct)
    {
        var rows = await db.CourseVersions.AsNoTracking()
            .Where(v => courseVersionIds.Contains(v.Id) && !v.Course.IsDeleted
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

        return rows.ToDictionary(row => row.Id, row => new CourseFacts(row.CourseId, row.Id, row.Language,
            [.. row.Lessons.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonFact(l.Id, l.ContentId))],
            row.Experiences));
    }

    /// <summary>
    /// Pozycje bloków <c>checklist</c> z <c>BodyJson</c> (także zagnieżdżonych). Katalog nie ma dla nich tabeli; JSON
    /// jest czytany ostrożnie: niepoprawny dokument albo blok o innym kształcie daje pustą listę / jest pomijany.
    /// </summary>
    internal static IReadOnlyList<ChecklistItemRef> ChecklistItems(string bodyJson)
    {
        try
        {
            using var document = JsonDocument.Parse(bodyJson);
            var items = new List<ChecklistItemRef>();
            Collect(document.RootElement, items);
            return [.. items.Distinct()];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void Collect(JsonElement element, List<ChecklistItemRef> items)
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
                            items.Add(new ChecklistItemRef(blockId, itemId));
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
