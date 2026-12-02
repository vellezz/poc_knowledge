namespace Materials.Contracts;

public sealed record CourseEnrolled(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid CourseId,
    Guid CourseVersionId,
    string Language);
