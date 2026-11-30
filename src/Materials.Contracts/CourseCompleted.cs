namespace Materials.Contracts;

public sealed record CourseCompleted(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid CourseId,
    Guid CourseVersionId,
    string Language);
