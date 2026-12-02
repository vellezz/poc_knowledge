namespace Materials.Application.Features.Reading;

public sealed record CourseModuleDto(Guid Id, string Title, IReadOnlyList<CourseLessonDto> Lessons);
