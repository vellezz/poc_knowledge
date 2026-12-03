namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record CourseModuleItem(string Title, IReadOnlyList<Guid> Lessons);
