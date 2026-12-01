using System.Linq.Expressions;
using Materials.Catalog.Domain.Model;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Workflow;

/// <summary>
/// Wspólna część obiegu wersji materiału i kursu: reguły przejścia (<c>PublishedAt</c> przy publikacji,
/// <c>ReviewComment</c> ustawiany przy odrzuceniu i czyszczony przy wysłaniu do recenzji), zajęcie wersji,
/// wypieranie poprzedniej opublikowanej oraz odczyty stanu. Podklasy dostarczają tylko to, co zależy od tabel:
/// zbiór wersji, filtr linii (rodzic + język), blokadę rodzica, guardy publikacji i zdarzenia.
/// </summary>
internal abstract class WorkflowSubjectBase<TVersion>(DbSet<TVersion> versions) : IWorkflowSubject
    where TVersion : class, IWorkflowVersion
{
    protected DbSet<TVersion> Versions { get; } = versions;

    public abstract SubjectKind Kind { get; }

    /// <summary>Warunek: wersja należy do linii (rodzic + język).</summary>
    protected abstract Expression<Func<TVersion, bool>> InLine(Guid parentId, string language);

    public abstract Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct);

    public abstract Task<Shared.Domain.Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct);

    public abstract Task<bool> LockParentAsync(Guid parentId, CancellationToken ct);

    public abstract object WithdrawnEvent(WorkflowHead head, DateTimeOffset now);

    public Task<List<Guid>> PublishedPeersAsync(WorkflowHead head, CancellationToken ct)
        => Versions.Where(InLine(head.ParentId, head.Language))
            .Where(v => v.State == VersionState.Published && v.Id != head.Id)
            .Select(v => v.Id).ToListAsync(ct);

    public Task<int> WithdrawPublishedAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => Versions.Where(v => versionIds.Contains(v.Id) && v.State == VersionState.Published)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);

    public Task<int> ClaimAsync(
        Guid versionId, VersionState from, VersionState to, DateTimeOffset now, string? comment, byte[]? rowVersion, CancellationToken ct)
    {
        var query = Versions.Where(v => v.Id == versionId && v.State == from);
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
        => await Versions.AsNoTracking().Where(v => v.Id == versionId).Select(v => (VersionState?)v.State).SingleOrDefaultAsync(ct);

    public async Task<(byte[] RowVersion, DateTimeOffset? PublishedAt)> ReadRowAsync(Guid versionId, CancellationToken ct)
    {
        var row = await Versions.AsNoTracking().Where(v => v.Id == versionId)
            .Select(v => new { v.RowVersion, v.PublishedAt }).SingleAsync(ct);
        return (row.RowVersion, row.PublishedAt);
    }
}
