using Materials.Activity.Entities;
using Materials.Activity.Ports;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Ingest;

/// <summary>
/// Zapis „tylko wyższa wartość” do <see cref="UserContentState"/> i <see cref="UserContentPosition"/>. Aktualizacja
/// jest jednym poleceniem <c>UPDATE</c> liczonym z bieżących wartości wiersza (maksimum, suma, najwcześniejszy
/// i najpóźniejszy czas), więc równoległe zdarzenia nie gubią się nawzajem. Gdy wiersza nie ma, jest dodawany
/// do kontekstu; wyścig dwóch wstawień kończy się naruszeniem indeksu unikalnego i ponowieniem zdarzenia.
/// </summary>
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
        var at = incoming.OccurredAt;
        var newPercent = percent ?? 0;
        var newPosition = position ?? 0;
        long delta = timeSpentDelta ?? 0;

        // SQL Server liczy wszystkie wyrażenia SET z wartości sprzed aktualizacji (także LastVersionId z LastActivityAt).
        var updated = await db.UserContentStates
            .Where(s => s.UserId == userId && s.ContentId == contentId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ProgressPercent, x => x.ProgressPercent < newPercent ? newPercent : x.ProgressPercent)
                .SetProperty(x => x.MaxPosition, x => x.MaxPosition < newPosition ? newPosition : x.MaxPosition)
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
                ProgressPercent = newPercent, MaxPosition = newPosition, TimeSpentSec = delta,
                Status = UserContentStatus.Started, FirstOpenedAt = at, LastActivityAt = at, ClientUpdatedAt = at,
            });
        }

        if (position is not null)
            await RecordPositionAsync(userId, contentId, version.Language, newPosition, ct);
    }

    private async Task RecordPositionAsync(string userId, Guid contentId, string language, int position, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var updated = await db.UserContentPositions
            .Where(p => p.UserId == userId && p.ContentId == contentId && p.Language == language)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Position, x => x.Position < position ? position : x.Position)
                .SetProperty(x => x.UpdatedAt, now), ct);

        if (updated == 0)
        {
            db.UserContentPositions.Add(new UserContentPosition
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, Language = language,
                Position = position, UpdatedAt = now,
            });
        }
    }
}
