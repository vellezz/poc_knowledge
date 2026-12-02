using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.CourseVersions;

internal sealed record CourseModuleWithLessons(CourseModuleRow Module, List<LessonRow> Lessons);
