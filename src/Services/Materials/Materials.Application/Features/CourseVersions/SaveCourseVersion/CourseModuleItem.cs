using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record CourseModuleItem([property: Required] string Title, IReadOnlyList<Guid> Lessons);
