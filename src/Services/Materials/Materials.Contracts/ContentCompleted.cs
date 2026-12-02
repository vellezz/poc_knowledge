namespace Materials.Contracts;

public sealed record ContentCompleted(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid ContentId,
    Guid VersionId,
    string Language);
