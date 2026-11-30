using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Workflow;

/// <summary>Obieg wersji materiału: odczyty, guardy z <see cref="PublishGuards"/> i zdarzenia <c>ContentPublished</c>/<c>ContentWithdrawn</c>.</summary>
internal sealed class ContentWorkflowSubject(CatalogDbContext db) : IWorkflowSubject
{
    public SubjectKind Kind => SubjectKind.Content;

    public Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct)
        => db.ContentVersions.AsNoTracking()
            .Where(v => v.Id == versionId && !v.Content.IsDeleted)
            .Select(v => new WorkflowHead(v.Id, v.ContentId, v.Language, v.State, v.Content.Slug))
            .SingleOrDefaultAsync(ct);

    public async Task<Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct)
    {
        var full = await db.ContentVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == head.Id, ct);
        if (full is null)
        {
            return Failure.NotFound($"Wersja {head.Id} nie istnieje.");
        }

        if (full.State == VersionState.Approved && await PublishGuards.CheckAsync(db, full, ct) is { } blocked)
        {
            return blocked;
        }

        var type = await db.Contents.Where(c => c.Id == head.ParentId).Select(c => (ContentType?)c.Type).SingleOrDefaultAsync(ct);
        return type is { } contentType
            ? new PublishSnapshot(full.RowVersion, at => WorkflowEvents.Published(head.ParentId, head.Slug, contentType, full, at))
            : Failure.NotFound($"Wersja {head.Id} nie istnieje.");
    }

    public async Task<bool> LockParentAsync(Guid parentId, CancellationToken ct)
        => (await db.Database
            .SqlQuery<int>($"SELECT 1 AS [Value] FROM [catalog].[contx_content] WITH (HOLDLOCK) WHERE [contx_id] = {parentId} AND [contx_is_deleted] = 0")
            .ToListAsync(ct)).Count > 0;

    public Task<List<Guid>> PublishedPeersAsync(WorkflowHead head, CancellationToken ct)
        => db.ContentVersions
            .Where(v => v.ContentId == head.ParentId && v.Language == head.Language && v.State == VersionState.Published && v.Id != head.Id)
            .Select(v => v.Id).ToListAsync(ct);

    public Task<int> WithdrawPublishedAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => db.ContentVersions.Where(v => versionIds.Contains(v.Id) && v.State == VersionState.Published)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);

    public Task<int> ClaimAsync(
        Guid versionId, VersionState from, VersionState to, DateTimeOffset now, string? comment, byte[]? rowVersion, CancellationToken ct)
    {
        var query = db.ContentVersions.Where(v => v.Id == versionId && v.State == from);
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
        => await db.ContentVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => (VersionState?)v.State).SingleOrDefaultAsync(ct);

    public async Task<(byte[] RowVersion, DateTimeOffset? PublishedAt)> ReadRowAsync(Guid versionId, CancellationToken ct)
    {
        var row = await db.ContentVersions.AsNoTracking().Where(v => v.Id == versionId)
            .Select(v => new { v.RowVersion, v.PublishedAt }).SingleAsync(ct);
        return (row.RowVersion, row.PublishedAt);
    }

    public object WithdrawnEvent(WorkflowHead head, DateTimeOffset now)
        => WorkflowEvents.Withdrawn(head.ParentId, head.Slug, head.Id, head.Language, now);
}
