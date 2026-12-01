using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stan i pozycje materiału operacjami zbiorowymi. Każda tabela dostaje jedno polecenie <c>UPDATE</c> liczone z bieżących
/// wartości wiersza (reguła <see cref="ProgressSnapshot.Merge"/>: maksimum, suma, najwcześniejszy i najpóźniejszy czas), więc
/// równoległe zdarzenia nie gubią się nawzajem. Gdy wiersza nie ma, jest wstawiany; wyścig dwóch wstawień kończy się
/// naruszeniem indeksu unikalnego i ponowieniem zdarzenia.
/// </summary>
/// <remarks>
/// <see cref="UserContentState.MaxPosition"/> (D9) to najwyższa pozycja w języku wersji najpóźniejszego (wg czasu klienta)
/// zastosowanego zdarzenia, czyli wartość z <see cref="UserContentPosition"/> dla języka <see cref="UserContentState.LastVersionId"/>.
/// Kolejność blokad jest stała — najpierw wiersz pozycji języka zdarzenia, potem wiersz stanu — także dla zdarzeń bez pozycji,
/// żeby odczyt pozycji w aktualizacji stanu nie zakleszczał się z równoległym zapisem pozycji.
/// </remarks>
internal sealed class ContentProgressRepository(ActivityWriteDbContext db, TimeProvider time) : IContentProgressRepository
{
    public async Task RecordProgressAsync(ContentProgress progress, ProgressEntry entry, CancellationToken ct)
    {
        db.Enlist(progress);
        var userId = progress.UserId.Value;
        var contentId = progress.ContentId;
        var versionId = entry.Version.VersionId;
        var language = entry.Version.Language;
        var at = entry.At;
        var newPercent = entry.PercentOrZero;
        var delta = entry.SecondsOrZero;

        await RecordPositionAsync(userId, contentId, language, entry.Position?.Value, ct);

        var languagePosition = db.ContentPositions
            .Where(p => p.UserId == userId && p.ContentId == contentId && p.Language == language)
            .Select(p => (int?)p.Position);

        // SQL Server liczy wszystkie wyrażenia SET z wartości sprzed aktualizacji (warunek „najpóźniejsze zdarzenie”
        // używa starego LastActivityAt dla LastVersionId i MaxPosition). Spóźnione zdarzenie tej samej wersji co
        // LastVersionId (ten sam język) też odświeża MaxPosition — pozycja języka mogła wzrosnąć.
        var updated = await db.ContentStates
            .Where(s => s.UserId == userId && s.ContentId == contentId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ProgressPercent, x => x.ProgressPercent < newPercent ? newPercent : x.ProgressPercent)
                .SetProperty(x => x.MaxPosition, x => x.LastActivityAt <= at || x.LastVersionId == versionId
                    ? languagePosition.FirstOrDefault() ?? 0
                    : x.MaxPosition)
                .SetProperty(x => x.TimeSpentSec, x => x.TimeSpentSec + delta)
                .SetProperty(x => x.LastVersionId, x => x.LastActivityAt <= at ? versionId : x.LastVersionId)
                .SetProperty(x => x.FirstOpenedAt, x => at < x.FirstOpenedAt ? at : x.FirstOpenedAt)
                .SetProperty(x => x.LastActivityAt, x => x.LastActivityAt < at ? at : x.LastActivityAt)
                .SetProperty(x => x.ClientUpdatedAt, x => x.ClientUpdatedAt < at ? at : x.ClientUpdatedAt), ct);

        if (updated == 0)
        {
            var start = ProgressSnapshot.Start(entry, await languagePosition.FirstOrDefaultAsync(ct) ?? 0);
            db.ContentStates.Add(new UserContentState
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, LastVersionId = start.LastVersionId,
                ProgressPercent = start.ProgressPercent, MaxPosition = start.MaxPosition, TimeSpentSec = start.TimeSpentSec,
                Status = start.Status, FirstOpenedAt = start.FirstOpenedAt, LastActivityAt = start.LastActivityAt,
                ClientUpdatedAt = start.ClientUpdatedAt,
            });
        }
    }

    /// <summary>
    /// Maksimum pozycji w języku; bez pozycji tylko blokuje istniejący wiersz języka (stała kolejność blokad).
    /// Nowy wiersz jest zapisywany od razu, bo aktualizacja stanu czyta go w tej samej transakcji.
    /// </summary>
    private async Task RecordPositionAsync(string userId, Guid contentId, string language, int? position, CancellationToken ct)
    {
        var row = db.ContentPositions.Where(p => p.UserId == userId && p.ContentId == contentId && p.Language == language);
        if (position is not { } value)
        {
            await row.ExecuteUpdateAsync(s => s.SetProperty(x => x.Position, x => x.Position), ct);
            return;
        }

        var now = time.GetUtcNow();
        var updated = await row.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Position, x => x.Position < value ? value : x.Position)
            .SetProperty(x => x.UpdatedAt, now), ct);

        if (updated == 0)
        {
            db.ContentPositions.Add(new UserContentPosition
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, Language = language,
                Position = value, UpdatedAt = now,
            });
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> TryCompleteAsync(ContentProgress progress, CompletionPolicy policy, DateTimeOffset at, CancellationToken ct)
    {
        db.Enlist(progress);
        var userId = progress.UserId.Value;
        var contentId = progress.ContentId;

        // Aktualizacja po kluczu głównym, nie po indeksie (użytkownik, materiał): transakcja zdarzenia trzyma już blokadę X
        // wiersza, a ponowne szukanie w indeksie unikalnym czekałoby na blokadę U klucza indeksu, którą trzyma równoległe
        // zdarzenie czekające na nasz wiersz (zakleszczenie). Odczyt identyfikatora (S, pokryty indeksem) jest z U zgodny.
        var stateId = await db.ContentStates
            .Where(s => s.UserId == userId && s.ContentId == contentId)
            .Select(s => (Guid?)s.Id)
            .SingleOrDefaultAsync(ct);
        if (stateId is not { } id)
            return false;

        // Próg czytania polityki jako warunek polecenia: sprawdzany na wartościach zatwierdzonych, pod blokadą wiersza.
        var candidate = db.ContentStates.Where(s => s.Id == id && s.Status != UserContentStatus.Completed);
        if (policy.RequiredPercent is { } percent)
            candidate = candidate.Where(s => s.ProgressPercent >= percent);
        if (policy.RequiredSeconds is { } seconds)
            candidate = candidate.Where(s => s.TimeSpentSec >= seconds);

        var updated = await candidate.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, UserContentStatus.Completed)
            .SetProperty(x => x.CompletedAt, at), ct);
        return updated > 0;
    }

    public Task<int> CountCompletedAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        var ids = contentIds.ToList();

        // FORCESEEK po indeksie (użytkownik, materiał): skan (wybierany na małej tabeli) czekałby na zablokowane wiersze
        // stanu innych użytkowników, a ich transakcje — na nasze (zakleszczenie między użytkownikami).
        // READCOMMITTEDLOCK: odczyt musi czekać na niezatwierdzone ukończenie innej lekcji (blokada X), a nie czytać
        // poprzedniej wersji wiersza — gwarancja „żadne ukończenie kursu nie ginie” nie może zależeć od opcji bazy
        // READ_COMMITTED_SNAPSHOT (wspieranym trybem pozostaje blokujące READ COMMITTED).
        return db.ContentStates
            .FromSql($"SELECT * FROM [activity].[ucsta_user_content_state] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [ucsta_user_id] = {userId.Value}")
            .CountAsync(s => ids.Contains(s.ContentId) && s.Status == UserContentStatus.Completed, ct);
    }

    public async Task<IReadOnlyList<UnfinishedContent>> UnfinishedAsync(UserId userId, CancellationToken ct)
        // READCOMMITTEDLOCK: stan zapisywany właśnie przez zdarzenie postępu (blokada X) ma być czekany i przeczytany po
        // zatwierdzeniu, a nie pominięty w starszej wersji — niezależnie od opcji READ_COMMITTED_SNAPSHOT bazy.
        => await db.ContentStates
            .FromSql($"SELECT * FROM [activity].[ucsta_user_content_state] WITH (READCOMMITTEDLOCK) WHERE [ucsta_user_id] = {userId.Value}")
            .AsNoTracking()
            .Where(s => s.Status != UserContentStatus.Completed)
            .Select(s => new UnfinishedContent(s.ContentId, s.LastVersionId))
            .ToListAsync(ct);
}
