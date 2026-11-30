using System.Text.Json;
using Materials.Activity.Ports;
using Materials.Catalog;
using Materials.Catalog.Entities;
using Microsoft.EntityFrameworkCore;

namespace Materials.Api.Composition;

/// <summary>
/// Implementacja portu Aktywności nad danymi Katalogu (host zna oba moduły; moduły nie znają siebie nawzajem).
/// Wersja „dostępna” to wersja nieusuniętego materiału (kursu) w stanie <c>published</c> albo <c>withdrawn</c>
/// z niepustym <c>PublishedAt</c> — czyli opublikowana teraz albo kiedyś (np. zastąpiona nowszą).
/// </summary>
internal sealed class CatalogFacts(CatalogDbContext db) : ICatalogFacts
{
    public async Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct)
    {
        var row = await db.ContentVersions.AsNoTracking()
            .Where(v => v.Id == versionId && !v.Content.IsDeleted
                        && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)))
            .Select(v => new
            {
                v.ContentId, v.Id, v.Language, v.CompletionPercent, v.CompletionMinSec, v.BodyJson,
                Quizzes = v.References
                    .Where(r => r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
                    .Select(r => r.ExternalId!.Value).Distinct().ToList(),
                Experiences = v.Experiences.Select(e => e.ExperienceCode).ToList(),
            })
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

        return row is null
            ? null
            : new VersionFacts(row.ContentId, row.Id, row.Language, row.CompletionPercent, row.CompletionMinSec,
                row.Quizzes, ChecklistItems(row.BodyJson), row.Experiences);
    }

    public async Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct)
    {
        var experiences = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId && !v.Content.IsDeleted
                        && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)))
            .Select(v => v.Experiences.Select(e => e.ExperienceCode).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0
            ? null
            : new ContentFacts(contentId, [.. experiences.SelectMany(codes => codes).Distinct(StringComparer.Ordinal)]);
    }

    public async Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
    {
        var row = await db.CourseVersions.AsNoTracking()
            .Where(v => v.Id == courseVersionId && !v.Course.IsDeleted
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
            .SingleOrDefaultAsync(ct);

        return row is null
            ? null
            : new CourseFacts(row.CourseId, row.Id, row.Language,
                [.. row.Lessons.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonFact(l.Id, l.ContentId))],
                row.Experiences);
    }

    public async Task<IReadOnlyList<Guid>> GetPublishedCourseIdsContainingAsync(Guid contentId, CancellationToken ct)
        => await db.Lessons.AsNoTracking()
            .Where(l => l.ContentId == contentId
                        && l.CourseModule.CourseVersion.State == VersionState.Published
                        && !l.CourseModule.CourseVersion.Course.IsDeleted)
            .Select(l => l.CourseModule.CourseVersion.CourseId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(ct);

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
