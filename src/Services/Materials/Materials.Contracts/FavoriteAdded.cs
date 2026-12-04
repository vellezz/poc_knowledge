namespace Materials.Contracts;

public sealed record FavoriteAdded(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid ContentId);
