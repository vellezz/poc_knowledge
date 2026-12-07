namespace Materials.Contracts;

public sealed record ContentWithdrawn(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid ContentId,
    Guid VersionId,
    string Language);
