namespace Materials.Infrastructure.Features.Library;

/// <summary>Zapis użytkownika na kurs (wiersz biblioteki).</summary>
internal sealed record EnrollmentEntry(Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt);
