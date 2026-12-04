namespace Materials.Contracts;

public sealed record ContentRated(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid ContentId,
    int Rating);
