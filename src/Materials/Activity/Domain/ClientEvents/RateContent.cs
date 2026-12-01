using Materials.Activity.Domain.Ratings;

namespace Materials.Activity.Domain.ClientEvents;

/// <summary><c>rating</c>: ocena materiału jako całości (wspólna dla języków).</summary>
public sealed record RateContent(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Rating Rating)
    : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.Rating;
}
