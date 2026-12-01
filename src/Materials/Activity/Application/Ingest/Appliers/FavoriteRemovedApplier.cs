using Materials.Activity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>favorite_removed</c>: twarde usunięcie wiersza ulubionych użytkownika (dane osobowe); bez zdarzenia. Nie pyta
/// Katalogu — użytkownik musi móc usunąć własny wiersz także po usunięciu materiału albo zmianie jego experience.
/// Idempotentne: <c>applied</c> również wtedy, gdy wiersza nie było.
/// </summary>
internal sealed class FavoriteRemovedApplier(ActivityDbContext db) : IClientEventApplier
{
    public string Type => ClientEventTypes.FavoriteRemoved;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
        => Task.FromResult(incoming.Event.ContentId is null ? Preparation.Ignore(IgnoreReason.InvalidValue) : Preparation.Ready);

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = incoming.Event.ContentId!.Value;
        return db.Favorites.Where(f => f.UserId == userId && f.ContentId == contentId).ExecuteDeleteAsync(ct);
    }
}
