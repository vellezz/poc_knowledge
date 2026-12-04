namespace Materials.Contracts;

public sealed record CourseFavoriteAdded(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string UserId,
    Guid CourseId);
