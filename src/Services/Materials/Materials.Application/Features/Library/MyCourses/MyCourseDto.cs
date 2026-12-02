using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Library.MyCourses;

public sealed record MyCourseDto(
    Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt,
    int CompletedLessons, int TotalLessons, IReadOnlyList<MyLessonDto> Lessons, CourseSummary Course);
