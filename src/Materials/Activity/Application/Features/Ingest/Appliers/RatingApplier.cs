using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Ratings;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>rating</c> (1–5): zapisuje albo nadpisuje ocenę materiału (wspólną dla języków) i emituje <c>ContentRated</c>.
/// Ocena starsza od zapisanej (wg czasu klienta) jest zastosowana, ale niczego nie zmienia i nie emituje zdarzenia.
/// </summary>
internal sealed class RatingApplier(EventChecks checks, IContentRatingRepository ratings) : ClientEventApplier<RateContent>
{
    public override string Type => ClientEventTypes.Rating;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, RateContent e, CancellationToken ct)
        => checks.ContentAsync(e.ContentId, incoming.Experience, ct);

    protected override async Task ApplyAsync(IncomingEvent incoming, RateContent e, Preparation preparation, CancellationToken ct)
    {
        var rating = ContentRating.Submit(incoming.UserId, e.ContentId, e.Rating, e.OccurredAt);
        if (await ratings.ApplyLatestAsync(rating, ct))
            rating.RecordRated();
    }
}
