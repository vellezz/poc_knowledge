namespace Materials.Contracts;

public sealed record CoursePublished(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    string Slug,
    Guid CourseVersionId,
    string Language,
    string[] Experiences,
    string[] Tags,
    bool IsMajorChange);
