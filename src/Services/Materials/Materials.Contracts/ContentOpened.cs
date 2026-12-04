namespace Materials.Contracts;

public sealed record ContentOpened(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid ContentId,
    Guid VersionId,
    string Language);
