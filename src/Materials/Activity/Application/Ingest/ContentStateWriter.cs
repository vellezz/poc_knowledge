using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Zapis „tylko wyższa wartość” do <see cref="UserContentPosition"/> i <see cref="UserContentState"/>. Każda tabela
/// dostaje jedno polecenie <c>UPDATE</c> liczone z bieżących wartości wiersza (maksimum, suma, najwcześniejszy
/// i najpóźniejszy czas), więc równoległe zdarzenia nie gubią się nawzajem. Gdy wiersza nie ma, jest wstawiany;
/// wyścig dwóch wstawień kończy się naruszeniem indeksu unikalnego i ponowieniem zdarzenia.
/// </summary>
/// <remarks>
/// <see cref="UserContentState.MaxPosition"/> (D9) to najwyższa pozycja w języku wersji najpóźniejszego (wg czasu
/// klienta) zastosowanego zdarzenia, czyli wartość z <see cref="UserContentPosition"/> dla języka
/// <see cref="UserContentState.LastVersionId"/>. Kolejność blokad jest stała — najpierw wiersz pozycji języka
/// zdarzenia, potem wiersz stanu — także dla zdarzeń bez pozycji, żeby odczyt pozycji w aktualizacji stanu nie
/// zakleszczał się z równoległym zapisem pozycji.
/// </remarks>
internal sealed class ContentStateWriter(ActivityDbContext db, TimeProvider time)
{
    /// <param name="percent">Procent postępu albo <c>null</c> (bez zmiany).</param>
    /// <param name="position">Pozycja czytania w języku wersji albo <c>null</c>.</param>
    /// <param name="timeSpentDelta">Przyrost czasu w sekundach albo <c>null</c>.</param>
    public async Task RecordAsync(
        IncomingEvent incoming, VersionFacts version, int? percent, int? position, int? timeSpentDelta, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = version.ContentId;
        var versionId = version.VersionId;
        var language = version.Language;
        var at = incoming.OccurredAt;
        var newPercent = percent ?? 0;
        long delta = timeSpentDelta ?? 0;

        await RecordPositionAsync(userId, contentId, language, position, ct);

        var languagePosition = db.UserContentPositions
            .Where(p => p.UserId == userId && p.ContentId == contentId && p.Language == language)
            .Select(p => (int?)p.Position);

        // SQL Server liczy wszystkie wyrażenia SET z wartości sprzed aktualizacji (warunek „najpóźniejsze zdarzenie”
        // używa starego LastActivityAt dla LastVersionId i MaxPosition). Spóźnione zdarzenie tej samej wersji co
        // LastVersionId (ten sam język) też odświeża MaxPosition — pozycja języka mogła wzrosnąć.
        var updated = await db.UserContentStates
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
            db.UserContentStates.Add(new UserContentState
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, LastVersionId = versionId,
                ProgressPercent = newPercent, MaxPosition = await languagePosition.FirstOrDefaultAsync(ct) ?? 0, TimeSpentSec = delta,
                Status = UserContentStatus.Started, FirstOpenedAt = at, LastActivityAt = at, ClientUpdatedAt = at,
            });
        }
    }

    /// <summary>
    /// Maksimum pozycji w języku; bez pozycji tylko blokuje istniejący wiersz języka (stała kolejność blokad).
    /// Nowy wiersz jest zapisywany od razu, bo aktualizacja stanu czyta go w tej samej transakcji.
    /// </summary>
    private async Task RecordPositionAsync(string userId, Guid contentId, string language, int? position, CancellationToken ct)
    {
        var row = db.UserContentPositions.Where(p => p.UserId == userId && p.ContentId == contentId && p.Language == language);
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
            db.UserContentPositions.Add(new UserContentPosition
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, Language = language,
                Position = value, UpdatedAt = now,
            });
            await db.SaveChangesAsync(ct);
        }
    }
}
