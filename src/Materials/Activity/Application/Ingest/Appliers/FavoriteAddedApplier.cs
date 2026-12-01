using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary><c>favorite_added</c>: wiersz ulubionych (jeden na materiał); <see cref="FavoriteAdded"/> tylko, gdy wiersz powstaje.</summary>
internal sealed class FavoriteAddedApplier(ActivityDbContext db, EventChecks checks) : IClientEventApplier
{
    public string Type => ClientEventTypes.FavoriteAdded;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => checks.ContentAsync(incoming, ct);

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = incoming.Event.ContentId!.Value;
        if (await db.Favorites.AnyAsync(f => f.UserId == userId && f.ContentId == contentId, ct))
            return;

        // Równoległe dodanie tego samego materiału kończy się naruszeniem indeksu unikalnego i ponowieniem zdarzenia,
        // które wtedy widzi istniejący wiersz.
        db.Favorites.Add(new Favorite { Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, AddedAt = incoming.OccurredAt });
        db.AddOutbox(new FavoriteAdded(Guid.CreateVersion7(), incoming.OccurredAt, userId, contentId));
    }
}
