namespace Materials.Application.Features.Reading.GetPublishedCourse;

public sealed record ReadingCourseModuleDto(Guid Id, string Title, IReadOnlyList<CourseLessonDto> Lessons);
