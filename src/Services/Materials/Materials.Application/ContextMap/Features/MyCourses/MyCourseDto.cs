using Materials.Application.Features.Reading;

namespace Materials.Application.ContextMap.Features.MyCourses;

/// <summary>
/// Zapis na kurs z postępem. <see cref="Lessons"/> to lekcje wersji zapisu, których materiał jest widoczny;
/// <see cref="TotalLessons"/> i <see cref="CompletedLessons"/> liczą tylko je, <see cref="LastLessonId"/> jest podany tylko,
/// gdy jest wśród nich. <see cref="Course"/> to streszczenie obecnie widocznej wersji kursu (tytuł do ekranu).
/// </summary>
public sealed record MyCourseDto(
    Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt,
    int CompletedLessons, int TotalLessons, IReadOnlyList<MyLessonDto> Lessons, CourseSummary Course);
