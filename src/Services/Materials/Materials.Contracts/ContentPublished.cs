namespace Materials.Contracts;

public sealed record ContentPublished(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid ContentId,
    string Slug,
    Guid VersionId,
    string Language,
    string ContentType,
    string[] Experiences,
    string[] Tags,
    bool IsMajorChange);
