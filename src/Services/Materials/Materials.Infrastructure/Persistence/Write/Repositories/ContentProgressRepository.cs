using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

/// <summary>
/// Postęp z pozycjami (dołączane zawsze, <see cref="ContentProgress.Positions"/>). Postęp i pozycje czytane są osobnymi
/// zapytaniami: złączenie trzymałoby blokadę wiersza postępu, czekając na pozycję zapisywaną przez równoległą transakcję, która
/// z kolei czeka na wiersz postępu. Spójność obu odczytów pilnują wersje wierszy postępu i pozycji.
/// </summary>
internal sealed class ContentProgressRepository(MaterialsWriteDbContext db) : IContentProgressRepository
{
    public Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.ContentProgresses.AsSplitQuery().SingleOrDefaultAsync(p => p.UserId == userId && p.ContentId == contentId, ct);

    public ContentProgress Add(ContentProgress progress) => db.ContentProgresses.Add(progress).Entity;

    public async Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct)
        => await db.ContentProgresses.AsSplitQuery()
            .Where(p => p.UserId == userId && p.Status != UserContentStatus.Completed)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CompletedContent>> CompletedAmongAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return [];

        var ids = contentIds.ToList();
        return await db.ContentProgresses.AsNoTracking().IgnoreAutoIncludes()
            .Where(p => p.UserId == userId && ids.Contains(p.ContentId) && p.CompletedAt != null)
            .Select(p => new CompletedContent(p.ContentId, p.CompletedAt!.Value))
            .ToListAsync(ct);
    }
}
