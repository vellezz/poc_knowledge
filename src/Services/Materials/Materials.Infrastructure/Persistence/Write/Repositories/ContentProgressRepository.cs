using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

/// <summary>
/// Postęp z pozycjami (dołączane zawsze, <see cref="ContentProgress.Positions"/>). Odczyty dla decyzji o innym agregacie
/// czekają na niezatwierdzone zmiany (<c>READCOMMITTEDLOCK</c>, niezależnie od <c>READ_COMMITTED_SNAPSHOT</c> bazy) i szukają
/// po indeksie użytkownika (<c>FORCESEEK</c>: skan małej tabeli czekałby na wiersze innych użytkowników).
/// Postęp i pozycje czytane są osobnymi zapytaniami: złączenie trzymałoby blokadę wiersza postępu, czekając na pozycję
/// zapisaną przez równoległą transakcję, która z kolei czeka na wiersz postępu (zakleszczenie). Spójność obu odczytów pilnują
/// wersje wierszy postępu i pozycji. Postęp śledzony już w tej jednostce pracy (reakcja na zdarzenie, które sam podniósł)
/// wraca bez zapytania: ponowny odczyt własnej pozycji czekałby na pozycję zablokowaną przez równoległą transakcję.
/// </summary>
internal sealed class ContentProgressRepository(MaterialsWriteDbContext db) : IContentProgressRepository
{
    public async Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.ContentProgresses.Local.SingleOrDefault(p => p.UserId == userId && p.ContentId == contentId)
           ?? await db.ContentProgresses.AsSplitQuery().SingleOrDefaultAsync(p => p.UserId == userId && p.ContentId == contentId, ct);

    public void Add(ContentProgress progress) => db.ContentProgresses.Add(progress);

    public async Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct)
        => await db.ContentProgresses
            .FromSql($"SELECT * FROM [materials].[ucsta_user_content_state] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [ucsta_user_id] = {userId.Value}")
            .Where(p => p.Status != UserContentStatus.Completed)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<int> CountCompletedAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return 0;

        var ids = contentIds.ToList();
        return await db.ContentProgresses
            .FromSql($"SELECT * FROM [materials].[ucsta_user_content_state] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [ucsta_user_id] = {userId.Value}")
            .IgnoreAutoIncludes()
            .AsNoTracking()
            .CountAsync(p => ids.Contains(p.ContentId) && p.Status == UserContentStatus.Completed, ct);
    }
}
