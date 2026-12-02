namespace Materials.Application.Library.Reading;

/// <summary>Zapis użytkownika na kurs (wiersz Aktywności).</summary>
public sealed record EnrollmentEntry(Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt);
