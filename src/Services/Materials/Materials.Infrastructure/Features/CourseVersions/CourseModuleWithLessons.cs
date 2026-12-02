using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.CourseVersions;

/// <summary>Wiersz modułu kursu z wierszami jego lekcji (złączonymi po identyfikatorze modułu).</summary>
internal sealed record CourseModuleWithLessons(CourseModuleRow Module, List<LessonRow> Lessons);
