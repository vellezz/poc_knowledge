using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Favorites;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary><c>favorite_added</c>: wiersz ulubionych (jeden na materiał); <c>FavoriteAdded</c> tylko, gdy wiersz powstaje.</summary>
internal sealed class FavoriteAddedApplier(EventChecks checks, IFavoriteRepository favorites) : ClientEventApplier<AddFavorite>
{
    public override string Type => ClientEventTypes.FavoriteAdded;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, AddFavorite e, CancellationToken ct)
        => checks.ContentAsync(e.ContentId, incoming.Experience, ct);

    protected override async Task ApplyAsync(IncomingEvent incoming, AddFavorite e, Preparation preparation, CancellationToken ct)
    {
        if (await favorites.ExistsAsync(incoming.UserId, e.ContentId, ct))
            return;

        // Równoległe dodanie tego samego materiału kończy się naruszeniem indeksu unikalnego i ponowieniem zdarzenia,
        // które wtedy widzi istniejący wiersz.
        favorites.Add(Favorite.Add(incoming.UserId, e.ContentId, e.OccurredAt));
    }
}
