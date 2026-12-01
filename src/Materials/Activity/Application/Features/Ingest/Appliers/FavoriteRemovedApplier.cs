using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Favorites;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>favorite_removed</c>: twarde usunięcie wiersza ulubionych użytkownika (dane osobowe); bez zdarzenia. Nie pyta
/// Katalogu (<see cref="RemoveFavorite"/>). Idempotentne: <c>applied</c> również wtedy, gdy wiersza nie było.
/// </summary>
internal sealed class FavoriteRemovedApplier(IFavoriteRepository favorites) : ClientEventApplier<RemoveFavorite>
{
    public override string Type => ClientEventTypes.FavoriteRemoved;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, RemoveFavorite e, CancellationToken ct)
        => Task.FromResult(Preparation.Ready);

    protected override Task ApplyAsync(IncomingEvent incoming, RemoveFavorite e, Preparation preparation, CancellationToken ct)
        => favorites.RemoveAsync(incoming.UserId, e.ContentId, ct);
}
