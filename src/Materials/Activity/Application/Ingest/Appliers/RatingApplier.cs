using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>rating</c> (1–5): zapisuje albo nadpisuje ocenę materiału (wspólną dla języków) i emituje <see cref="ContentRated"/>.
/// Ocena starsza od zapisanej (wg czasu klienta) jest zastosowana, ale niczego nie zmienia i nie emituje zdarzenia.
/// </summary>
internal sealed class RatingApplier(ActivityDbContext db, EventChecks checks) : IClientEventApplier
{
    public string Type => ClientEventTypes.Rating;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
        => incoming.Event.Rating is >= 1 and <= 5
            ? checks.ContentAsync(incoming, ct)
            : Task.FromResult(Preparation.Ignore(IgnoreReason.InvalidValue));

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = incoming.Event.ContentId!.Value;
        var rating = incoming.Event.Rating!.Value;
        var at = incoming.OccurredAt;
        var row = db.ContentRatings.Where(r => r.UserId == userId && r.ContentId == contentId);

        var changed = await LatestWins.ApplyAsync(
            () => row.Where(r => r.At <= at).ExecuteUpdateAsync(s => s.SetProperty(r => r.Rating, rating).SetProperty(r => r.At, at), ct),
            () => row.AnyAsync(ct),
            () => db.ContentRatings.Add(new ContentRating
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, Rating = rating, At = at,
            }));

        if (changed)
            db.AddOutbox(new ContentRated(Guid.CreateVersion7(), at, userId, contentId, rating));
    }
}
