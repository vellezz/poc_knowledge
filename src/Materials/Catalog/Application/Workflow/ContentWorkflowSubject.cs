using System.Linq.Expressions;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Obieg wersji materiału: odczyty, guardy z <see cref="PublishGuards"/> i zdarzenia <c>ContentPublished</c>/<c>ContentWithdrawn</c>.</summary>
internal sealed class ContentWorkflowSubject(CatalogDbContext db) : WorkflowSubjectBase<ContentVersion>(db.ContentVersions)
{
    public override SubjectKind Kind => SubjectKind.Content;

    protected override Expression<Func<ContentVersion, bool>> InLine(Guid parentId, string language)
        => v => v.ContentId == parentId && v.Language == language;

    /// <summary>
    /// Dwa osobne odczyty (wersja, potem żywy rodzic), bez złączenia: odczyt wersji nie trzyma blokady, gdy czeka na wiersz
    /// rodzica zajęty przez zapis szkicu (rodzic -> wersja), więc nie może z nim wejść w zakleszczenie.
    /// </summary>
    public override async Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct)
    {
        var version = await db.ContentVersions.AsNoTracking().Where(v => v.Id == versionId)
            .Select(v => new { v.ContentId, v.Language, v.State }).SingleOrDefaultAsync(ct);
        if (version is null)
        {
            return null;
        }

        var slug = await db.Contents.AsNoTracking().Where(c => c.Id == version.ContentId && !c.IsDeleted)
            .Select(c => c.Slug).SingleOrDefaultAsync(ct);
        return slug is null ? null : new WorkflowHead(versionId, version.ContentId, version.Language, version.State, slug);
    }

    public override async Task<Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct)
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

    public override async Task<bool> LockParentAsync(Guid parentId, CancellationToken ct)
        => (await db.Database
            .SqlQuery<int>($"SELECT 1 AS [Value] FROM [catalog].[contx_content] WITH (HOLDLOCK) WHERE [contx_id] = {parentId} AND [contx_is_deleted] = 0")
            .ToListAsync(ct)).Count > 0;

    public override object WithdrawnEvent(WorkflowHead head, DateTimeOffset now)
        => WorkflowEvents.Withdrawn(head.ParentId, head.Slug, head.Id, head.Language, now);
}
