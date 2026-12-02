namespace Materials.Infrastructure.Features.Library;

internal sealed record EnrollmentEntry(Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt);
