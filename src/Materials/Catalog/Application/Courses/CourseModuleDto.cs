namespace Materials.Catalog.Application.Courses;

public sealed record CourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);
