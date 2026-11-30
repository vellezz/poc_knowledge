namespace Materials.Contracts;

public sealed record CourseWithdrawn(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    string Slug,
    Guid VersionId,
    string Language);
