using System.Text.Json;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Library.CatalogView;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Library;

internal sealed class CatalogFactsQueries(MaterialsReadDbContext db) : ICatalogFacts
{
    private readonly Dictionary<(string Kind, Guid Id), object?> _remembered = [];

    public Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct)
        => RememberedAsync("version", versionId, async () => (await VersionsAsync([versionId], ct)).GetValueOrDefault(versionId));

    public async Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => await VersionsAsync(versionIds, ct);

    public async Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct)
        => await RememberedAsync<IReadOnlyList<ChecklistItemRef>>("checklist", versionId, async () => await ChecklistItemsAsync(versionId, ct)) ?? [];

    public Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct)
        => RememberedAsync("content", contentId, () => ContentAsync(contentId, ct));

    public Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
        => RememberedAsync("course", courseVersionId, async () => (await CourseVersionsAsync([courseVersionId], ct)).GetValueOrDefault(courseVersionId));

    public Task<bool> ExperienceExistsAsync(ExperienceCode code, CancellationToken ct) => db.Experiences.AsNoTracking().AnyAsync(e => e.Code == code, ct);

    private async Task<T?> RememberedAsync<T>(string kind, Guid id, Func<Task<T?>> read)
        where T : class
    {
        if (!_remembered.TryGetValue((kind, id), out var fact))
            _remembered[(kind, id)] = fact = await read();
        return (T?)fact;
    }

    private async Task<IReadOnlyList<ChecklistItemRef>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        var body = await AvailableContentVersions().Where(v => v.Id == versionId).Select(v => v.BodyJson).SingleOrDefaultAsync(ct);
        return body is null ? [] : ChecklistItems(body);
    }

    private async Task<ContentFacts?> ContentAsync(Guid contentId, CancellationToken ct)
    {
        var experiences = await AvailableContentVersions()
            .Where(v => v.ContentId == contentId)
            .Select(v => db.ContentVersionExperiences.Where(e => e.VersionId == v.Id).Select(e => e.ExperienceCode).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0 ? null : new ContentFacts(contentId, [.. experiences.SelectMany(codes => codes).Distinct()]);
    }

    public async Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => await CourseVersionsAsync(courseVersionIds, ct);

    private async Task<Dictionary<Guid, VersionFacts>> VersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
    {
        if (versionIds.Count == 0)
            return [];

        var ids = versionIds.Distinct().ToList();
        var rows = await AvailableContentVersions()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new
            {
                v.ContentId, v.Id, v.Language, v.CompletionPercent, v.CompletionMinSec,
                Quizzes = db.ContentVersionReferences
                    .Where(r => r.VersionId == v.Id && r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
                    .Select(r => r.ExternalId!.Value).ToList(),
                Experiences = db.ContentVersionExperiences.Where(e => e.VersionId == v.Id).Select(e => e.ExperienceCode).ToList(),
            })
            .AsSingleQuery()
            .ToListAsync(ct);

        return rows.ToDictionary(row => row.Id, row => new VersionFacts(row.ContentId, row.Id, row.Language, row.CompletionPercent,
            row.CompletionMinSec, [.. row.Quizzes.Distinct()], row.Experiences));
    }

    private async Task<Dictionary<Guid, CourseFacts>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        if (courseVersionIds.Count == 0)
            return [];

        var ids = courseVersionIds.Distinct().ToList();
        var rows = await (
                from v in db.CourseVersions
                join c in db.Courses on v.CourseId equals c.Id
                where ids.Contains(v.Id)
                      && (v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null))
                select new
                {
                    v.CourseId, v.Id, v.Language,
                    Lessons = (
                        from m in db.CourseModules
                        where m.CourseVersionId == v.Id
                        join l in db.Lessons on m.Id equals l.CourseModuleId
                        select new { l.Id, l.ContentId, ModuleOrder = m.Order, l.Order }).ToList(),
                    Experiences = db.CourseVersionExperiences.Where(e => e.VersionId == v.Id).Select(e => e.ExperienceCode).ToList(),
                })
            .AsSplitQuery()
            .ToListAsync(ct);

        return rows.ToDictionary(row => row.Id, row => new CourseFacts(row.CourseId, row.Id, row.Language,
            [.. row.Lessons.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonFact(l.Id, l.ContentId))],
            row.Experiences));
    }

    private IQueryable<ContentVersionRow> AvailableContentVersions()
        => from v in db.ContentVersions
           join c in db.Contents on v.ContentId equals c.Id
           where v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null)
           select v;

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
