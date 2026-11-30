using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Ingest.Appliers;

/// <summary><c>favorite_removed</c>: twarde usunięcie wiersza ulubionych (dane osobowe); bez zdarzenia.</summary>
internal sealed class FavoriteRemovedApplier(ActivityDbContext db, EventChecks checks) : IClientEventApplier
{
    public string Type => ClientEventTypes.FavoriteRemoved;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => checks.ContentAsync(incoming, ct);

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = incoming.Event.ContentId!.Value;
        return db.Favorites.Where(f => f.UserId == userId && f.ContentId == contentId).ExecuteDeleteAsync(ct);
    }
}
