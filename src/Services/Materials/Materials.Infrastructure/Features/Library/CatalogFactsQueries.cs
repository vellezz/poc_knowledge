using Materials.Application.Features.Library.Ports;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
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

    public async Task<PublishedCourseFacts?> GetCourseAsync(Guid courseId, CancellationToken ct)
    {
        var id = CourseId.From(courseId);
        var experiences = await AvailableCourseVersions()
            .Where(v => v.CourseId == id)
            .Select(v => v.Experiences.Select(e => e.Code).ToList())
            .ToListAsync(ct);

        return experiences.Count == 0 ? null : new PublishedCourseFacts(courseId, [.. experiences.SelectMany(codes => codes).Distinct()]);
    }

    public Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
        => RememberedAsync(_courses, courseVersionId, async () => (await CourseVersionsAsync([courseVersionId], ct)).GetValueOrDefault(courseVersionId));

    public Task<bool> ExperienceExistsAsync(ExperienceCode code, CancellationToken ct) => db.Experiences.AsNoTracking().AnyAsync(e => e.Code == code, ct);

    private async Task<IReadOnlyList<ChecklistItemRef>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        var id = ContentVersionId.From(versionId);
        return await AvailableContentVersions().Where(v => v.Id == id)
            .SelectMany(v => v.ChecklistItems).Select(item => new ChecklistItemRef(item.BlockId, item.ItemId)).ToListAsync(ct);
    }

    private static async Task<T> RememberedAsync<T>(Dictionary<Guid, T> remembered, Guid id, Func<Task<T>> read)
    {
        if (!remembered.TryGetValue(id, out var fact))
            remembered[id] = fact = await read();
        return fact;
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
        var rows = await AvailableCourseVersions()
            .Where(v => ids.Contains(v.Id))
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

    private IQueryable<CourseVersion> AvailableCourseVersions()
        => db.CourseVersions.AsNoTracking()
            .Where(v => v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null));

    private IQueryable<ContentVersion> AvailableContentVersions()
        => db.ContentVersions.AsNoTracking()
            .Where(v => v.State == VersionState.Published || (v.State == VersionState.Withdrawn && v.PublishedAt != null));
}
