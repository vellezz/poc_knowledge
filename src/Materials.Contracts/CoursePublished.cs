namespace Materials.Contracts;

public sealed record CoursePublished(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    string Slug,
    Guid VersionId,
    string Language,
    string[] Experiences,
    string[] Tags,
    bool IsMajorChange);
