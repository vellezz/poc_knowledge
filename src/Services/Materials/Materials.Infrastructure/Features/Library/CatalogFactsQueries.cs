using System.Text.Json;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Library.CatalogView;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Library;

internal sealed class CatalogFactsQueries(MaterialsDbContext db) : ICatalogFacts
{
    // One batch of client events asks for the same version, content or course many times within its scope.
    private readonly Dictionary<Guid, VersionFacts?> _versions = [];
    private readonly Dictionary<Guid, IReadOnlyList<ChecklistItemRef>> _checklists = [];
    private readonly Dictionary<Guid, ContentFacts?> _contents = [];
    private readonly Dictionary<Guid, CourseFacts?> _courses = [];

    public Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct)
        => RememberedAsync(_versions, versionId, async () => (await VersionsAsync([versionId], ct)).GetValueOrDefault(versionId));

    public async Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => await VersionsAsync(versionIds, ct);

    public Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct)
        => RememberedAsync(_checklists, versionId, () => ChecklistItemsAsync(versionId, ct));

    public Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct)
        => RememberedAsync(_contents, contentId, () => ContentAsync(contentId, ct));

    public Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
        => RememberedAsync(_courses, courseVersionId, async () => (await CourseVersionsAsync([courseVersionId], ct)).GetValueOrDefault(courseVersionId));

    public Task<bool> ExperienceExistsAsync(ExperienceCode code, CancellationToken ct) => db.Experiences.AsNoTracking().AnyAsync(e => e.Code == code, ct);

    private static async Task<T> RememberedAsync<T>(Dictionary<Guid, T> remembered, Guid id, Func<Task<T>> read)
    {
        if (!remembered.TryGetValue(id, out var fact))
            remembered[id] = fact = await read();
        return fact;
    }

    private async Task<IReadOnlyList<ChecklistItemRef>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        var id = ContentVersionId.From(versionId);
        var body = await AvailableContentVersions().Where(v => v.Id == id).Select(v => v.Body.Json).SingleOrDefaultAsync(ct);
        return body is null ? [] : ChecklistItems(body);
    }

    private async Task<ContentFacts?> ContentAsync(Guid contentId, CancellationToken ct)
    {
        var id = ContentId.From(contentId);
        var experiences = await AvailableContentVersions()
            .Where(v => v.ContentId == id)
            .Select(v => v.Experiences.Select(e => e.Code).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0 ? null : new ContentFacts(contentId, [.. experiences.SelectMany(codes => codes).Distinct()]);
    }

    public async Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => await CourseVersionsAsync(courseVersionIds, ct);

    private async Task<Dictionary<Guid, VersionFacts>> VersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
    {
        if (versionIds.Count == 0)
            return [];

        var ids = versionIds.Distinct().Select(ContentVersionId.From).ToList();
        var rows = await AvailableContentVersions()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new
            {
                v.ContentId, v.Id, v.Language, v.Completion.Percent, v.Completion.MinSec,
                Quizzes = v.References
                    .Where(r => r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
                    .Select(r => r.ExternalId!.Value).ToList(),
                Experiences = v.Experiences.Select(e => e.Code).ToList(),
            })
            .AsSingleQuery()
            .ToListAsync(ct);

        return rows.ToDictionary(row => row.Id.Value, row => new VersionFacts(row.ContentId.Value, row.Id.Value, row.Language, row.Percent,
            row.MinSec, [.. row.Quizzes.Distinct()], row.Experiences));
    }

    private async Task<Dictionary<Guid, CourseFacts>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        if (courseVersionIds.Count == 0)
            return [];

        var ids = courseVersionIds.Distinct().Select(CourseVersionId.From).ToList();
        var rows = await db.CourseVersions.AsNoTracking()
            .Where(v => ids.Contains(v.Id) && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)))
            .Select(v => new
            {
                v.CourseId, v.Id, v.Language,
                Lessons = v.Modules.SelectMany(m => m.Lessons, (m, l) => new { l.Id, l.ContentId, ModuleOrder = m.Order, l.Order }).ToList(),
                Experiences = v.Experiences.Select(e => e.Code).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        return rows.ToDictionary(row => row.Id.Value, row => new CourseFacts(row.CourseId.Value, row.Id.Value, row.Language,
            [.. row.Lessons.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonFact(l.Id.Value, l.ContentId.Value))],
            row.Experiences));
    }

    private IQueryable<ContentVersion> AvailableContentVersions()
        => db.ContentVersions.AsNoTracking()
            .Where(v => v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null));

    private static List<ChecklistItemRef> ChecklistItems(string bodyJson)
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
