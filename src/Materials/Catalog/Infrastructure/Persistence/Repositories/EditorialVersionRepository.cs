using System.Linq.Expressions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

/// <summary>
/// Wspólna część repozytoriów wersji materiału i kursu: odczyty migawek, zajęcia (warunkowe UPDATE-y) i zdjęcia zbiorcze.
/// Reguły (stany otwarte, skutki przejścia) przychodzą z domeny jako dane; tu jest tylko ich atomowe wykonanie.
/// Podklasy dostarczają to, co zależy od tabel: zbiór wersji, filtry po identyfikatorze, rodzicu i linii, kolekcje.
/// </summary>
internal abstract class EditorialVersionRepository<TVersion, TId, TParentId>(CatalogWriteDbContext db)
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId
    where TParentId : struct
{
    protected CatalogWriteDbContext Db { get; } = db;

    protected abstract DbSet<TVersion> Versions { get; }

    protected abstract Expression<Func<TVersion, bool>> ById(TId id);

    protected abstract Expression<Func<TVersion, bool>> ByIds(IReadOnlyCollection<TId> ids);

    protected abstract Expression<Func<TVersion, bool>> OfParent(TParentId parentId);

    protected abstract Expression<Func<TVersion, bool>> InLine(TParentId parentId, LanguageCode language);

    /// <summary>Inne wersje linii wersji <paramref name="version"/> (ten sam rodzic i język).</summary>
    protected abstract Expression<Func<TVersion, bool>> PeersOf(TVersion version);

    protected abstract IQueryable<TVersion> WithCollections(IQueryable<TVersion> query);

    public async Task<TVersion?> FindAsync(TId id, CancellationToken ct)
    {
        var version = await WithCollections(Versions.AsNoTracking()).SingleOrDefaultAsync(ById(id), ct);
        return version is null ? null : Db.Enlist(version);
    }

    public async Task<TVersion?> FindForRevisionAsync(TId id, CancellationToken ct)
    {
        var version = await WithCollections(Versions).SingleOrDefaultAsync(ById(id), ct);
        return version is null ? null : Db.Enlist(version);
    }

    public Task<bool> AnyInLineAsync(TParentId parentId, LanguageCode language, IReadOnlyCollection<VersionState> states, CancellationToken ct)
        => Versions.Where(InLine(parentId, language)).AnyAsync(v => states.Contains(v.State), ct);

    public async Task<VersionNo?> HighestVersionNoAsync(TParentId parentId, LanguageCode language, CancellationToken ct)
    {
        var highest = await Versions.Where(InLine(parentId, language)).OrderByDescending(v => v.VersionNo).Select(v => v.VersionNo).Take(1).ToListAsync(ct);
        return highest.Count == 0 ? null : highest[0];
    }

    public void Add(TVersion version) => Versions.Add(version);

    public async Task<bool> TryClaimDraftAsync(TVersion version, byte[] expectedRowVersion, CancellationToken ct)
    {
        const VersionState editable = EditorialWorkflow.EditableState;
        var claimed = await Versions
            .Where(ById(version.Id))
            .Where(v => v.RowVersion == expectedRowVersion && v.State == editable)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, v => v.Title), ct);
        if (claimed == 0)
        {
            return false;
        }

        var rowVersion = await Versions.Where(ById(version.Id)).Select(v => v.RowVersion).SingleAsync(ct);
        var entry = Db.Entry(version);
        entry.Property(v => v.RowVersion).OriginalValue = rowVersion;
        entry.Property(v => v.Title).IsModified = true;
        return true;
    }

    public async Task<bool> TryClaimTransitionAsync(TVersion version, WorkflowStep step, DateTimeOffset now, CancellationToken ct)
    {
        var from = step.From;
        var query = Versions.Where(ById(version.Id)).Where(v => v.State == from);
        if (step.Transition.RequiresUnchangedContent)
        {
            var rowVersion = version.RowVersion;
            query = query.Where(v => v.RowVersion == rowVersion);
        }

        var transition = step.Transition;
        var reviewComment = step.NewReviewComment;
        return await query.ExecuteUpdateAsync(s =>
        {
            s.SetProperty(v => v.State, transition.To);
            if (transition.StampsPublication)
            {
                s.SetProperty(v => v.PublishedAt, (DateTimeOffset?)now);
            }

            if (transition.ReviewComment != ReviewCommentChange.Keep)
            {
                s.SetProperty(v => v.ReviewComment, reviewComment);
            }
        }, ct) > 0;
    }

    public async Task<VersionState?> FindStateAsync(TId id, CancellationToken ct)
        => await Versions.AsNoTracking().Where(ById(id)).Select(v => (VersionState?)v.State).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<TId>?> SupersedePublishedAsync(TVersion publishing, CancellationToken ct)
    {
        var published = EditorialWorkflow.Withdrawal.From;
        var previous = await Versions.Where(PeersOf(publishing)).Where(v => v.State == EF.Constant(published)).Select(v => v.Id).ToListAsync(ct);
        if (previous.Count > 0 && await WithdrawAsync(previous, ct) != previous.Count)
        {
            return null;
        }

        return previous;
    }

    public async Task<IReadOnlyList<PublishedVersion<TId>>?> WithdrawPublishedAsync(TParentId parentId, CancellationToken ct)
    {
        var publishedState = EditorialWorkflow.Withdrawal.From;
        var published = await Versions.Where(OfParent(parentId)).Where(v => v.State == EF.Constant(publishedState))
            .Select(v => new { v.Id, v.Language }).ToListAsync(ct);
        if (published.Count > 0 && await WithdrawAsync([.. published.Select(v => v.Id)], ct) != published.Count)
        {
            return null;
        }

        return [.. published.Select(v => new PublishedVersion<TId>(v.Id, v.Language))];
    }

    public async Task<VersionStamp> ReadStampAsync(TId id, CancellationToken ct)
    {
        var row = await Versions.AsNoTracking().Where(ById(id)).Select(v => new { v.RowVersion, v.PublishedAt }).SingleAsync(ct);
        return new VersionStamp(row.RowVersion, row.PublishedAt);
    }

    public async Task<IReadOnlyList<VersionLineFact>> LineFactsAsync(TParentId parentId, CancellationToken ct)
    {
        var rows = await Versions.AsNoTracking().Where(OfParent(parentId))
            .Select(v => new { v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange }).ToListAsync(ct);
        return [.. rows.Select(v => new VersionLineFact(v.Id.Value, v.Language.Value, v.VersionNo.Value, v.State, v.IsMajorChange))];
    }

    /// <summary>Przejście <see cref="EditorialWorkflow.Withdrawal"/> wykonane zbiorczo, tylko na wersjach wciąż w stanie wyjściowym.</summary>
    private Task<int> WithdrawAsync(IReadOnlyCollection<TId> ids, CancellationToken ct)
    {
        var (from, to) = (EditorialWorkflow.Withdrawal.From, EditorialWorkflow.Withdrawal.To);
        return Versions.Where(ByIds(ids)).Where(v => v.State == EF.Constant(from))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, _ => EF.Constant(to)), ct);
    }
}
