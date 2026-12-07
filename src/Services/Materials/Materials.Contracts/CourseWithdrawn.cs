namespace Materials.Contracts;

public sealed record CourseWithdrawn(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    Guid CourseVersionId,
    string Language);
