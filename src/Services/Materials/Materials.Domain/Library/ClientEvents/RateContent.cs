using Materials.Domain.Library.Ratings;

namespace Materials.Domain.Library.ClientEvents;

/// <summary><c>rating</c>: ocena materiału jako całości (wspólna dla języków).</summary>
public sealed record RateContent(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Rating Rating)
    : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.Rating;
}
