namespace Materials.Domain.Library.Learners;

/// <summary>Kurs, na który użytkownik jest zapisany, z wersją zapisu.</summary>
public sealed record FollowedCourse(Guid CourseId, Guid CourseVersionId);
