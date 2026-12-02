using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.CourseVersions;

internal sealed record CourseVersionWithChildren(
    CourseVersionRow Version,
    List<CourseVersionExperienceRow> Experiences,
    List<CourseVersionTagRow> Tags,
    List<CourseModuleWithLessons> Modules);
