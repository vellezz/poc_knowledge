namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

public sealed record CourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);
