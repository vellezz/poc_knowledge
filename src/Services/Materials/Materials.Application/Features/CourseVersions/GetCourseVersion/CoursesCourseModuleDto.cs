namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

public sealed record CoursesCourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);
