namespace Materials.Catalog.Application.Features.Courses;

public sealed record CourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);
