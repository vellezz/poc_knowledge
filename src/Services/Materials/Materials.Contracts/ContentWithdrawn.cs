namespace Materials.Contracts;

public sealed record ContentWithdrawn(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid ContentId,
    string Slug,
    Guid VersionId,
    string Language);
