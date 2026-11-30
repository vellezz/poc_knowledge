using Materials.Catalog.Entities;
using Materials.Catalog.Workflow;
using Materials.Contracts;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Courses;

/// <summary>Obieg wersji kursu: odczyty, guardy z <see cref="CoursePublishGuards"/> i zdarzenia <c>CoursePublished</c>/<c>CourseWithdrawn</c>.</summary>
internal sealed class CourseWorkflowSubject(CatalogDbContext db) : IWorkflowSubject
{
    public SubjectKind Kind => SubjectKind.Course;

    public Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct)
        => db.CourseVersions.AsNoTracking()
            .Where(v => v.Id == versionId && !v.Course.IsDeleted)
            .Select(v => new WorkflowHead(v.Id, v.CourseId, v.Language, v.State, v.Course.Slug))
            .SingleOrDefaultAsync(ct);

    public async Task<Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct)
    {
        var full = await db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == head.Id && !v.Course.IsDeleted, ct);
        if (full is null)
        {
            return Failure.NotFound($"Wersja {head.Id} nie istnieje.");
        }

        if (full.State == VersionState.Approved && await CoursePublishGuards.CheckAsync(db, full, ct) is { } blocked)
        {
            return blocked;
        }

        return new PublishSnapshot(full.RowVersion, at => new CoursePublished(
            Guid.NewGuid(), at, head.ParentId, head.Slug, full.Id, full.Language,
            [.. full.Experiences.Select(e => e.ExperienceCode).Order(StringComparer.Ordinal)],
            [.. full.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
            full.IsMajorChange));
    }

    public async Task<bool> LockParentAsync(Guid parentId, CancellationToken ct)
        => (await db.Database
            .SqlQuery<int>($"SELECT 1 AS [Value] FROM [catalog].[courx_course] WITH (HOLDLOCK) WHERE [courx_id] = {parentId} AND [courx_is_deleted] = 0")
            .ToListAsync(ct)).Count > 0;

    public Task<List<Guid>> PublishedPeersAsync(WorkflowHead head, CancellationToken ct)
        => db.CourseVersions
            .Where(v => v.CourseId == head.ParentId && v.Language == head.Language && v.State == VersionState.Published && v.Id != head.Id)
            .Select(v => v.Id).ToListAsync(ct);

    public Task<int> WithdrawPublishedAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => db.CourseVersions.Where(v => versionIds.Contains(v.Id) && v.State == VersionState.Published)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);

    public Task<int> ClaimAsync(
        Guid versionId, VersionState from, VersionState to, DateTimeOffset now, string? comment, byte[]? rowVersion, CancellationToken ct)
    {
        var query = db.CourseVersions.Where(v => v.Id == versionId && v.State == from);
        if (rowVersion is not null)
        {
            query = query.Where(v => v.RowVersion == rowVersion);
        }

        return query.ExecuteUpdateAsync(s =>
        {
            s.SetProperty(v => v.State, to);
            if (to == VersionState.Published)
            {
                s.SetProperty(v => v.PublishedAt, (DateTimeOffset?)now);
            }

            if (from == VersionState.InReview && to == VersionState.Draft)
            {
                s.SetProperty(v => v.ReviewComment, comment);
            }
            else if (from == VersionState.Draft && to == VersionState.InReview)
            {
                s.SetProperty(v => v.ReviewComment, (string?)null);
            }
        }, ct);
    }

    public async Task<VersionState?> StateOfAsync(Guid versionId, CancellationToken ct)
        => await db.CourseVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => (VersionState?)v.State).SingleOrDefaultAsync(ct);

    public async Task<(byte[] RowVersion, DateTimeOffset? PublishedAt)> ReadRowAsync(Guid versionId, CancellationToken ct)
    {
        var row = await db.CourseVersions.AsNoTracking().Where(v => v.Id == versionId)
            .Select(v => new { v.RowVersion, v.PublishedAt }).SingleAsync(ct);
        return (row.RowVersion, row.PublishedAt);
    }

    public object WithdrawnEvent(WorkflowHead head, DateTimeOffset now) => Withdrawn(head.ParentId, head.Slug, head.Id, head.Language, now);

    public static CourseWithdrawn Withdrawn(Guid courseId, string slug, Guid versionId, string language, DateTimeOffset at)
        => new(Guid.NewGuid(), at, courseId, slug, versionId, language);
}
