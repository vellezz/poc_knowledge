using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>Wiersz wersji kursu z wierszami jej experience, tagów i modułów (złączonymi po identyfikatorze wersji).</summary>
internal sealed record CourseVersionWithChildren(
    CourseVersionRow Version,
    List<CourseVersionExperienceRow> Experiences,
    List<CourseVersionTagRow> Tags,
    List<CourseModuleWithLessons> Modules);
