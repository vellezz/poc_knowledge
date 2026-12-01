using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>
/// Blokady publikacji wersji kursu, sprawdzane w kolejności: experience, lekcje (kurs ma lekcje, a każdy moduł ma
/// co najmniej jedną), a na końcu opublikowanie wszystkich lekcji w języku wersji. Porażka to 409.
/// </summary>
public static class CoursePublicationGuards
{
    /// <summary>Blokady wynikające z samej wersji.</summary>
    public static Result<Done> CheckVersion(CourseVersion version)
    {
        if (version.Experiences.Count == 0)
        {
            return Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");
        }

        if (version.Modules.Count == 0 || version.Modules.Any(m => m.Lessons.Count == 0))
        {
            return Failure.Conflict(CatalogErrorCodes.LessonsRequired, "Publikacja wymaga co najmniej jednej lekcji w każdym module.");
        }

        return Done.Value;
    }

    /// <summary>Materiały lekcji (bez powtórzeń), które muszą mieć opublikowaną wersję w języku wersji kursu.</summary>
    public static IReadOnlyList<Guid> LessonContents(CourseVersion version)
        => [.. version.Modules.SelectMany(m => m.Lessons).Select(l => l.ContentId.Value).Distinct()];

    /// <param name="published">Materiały spośród <see cref="LessonContents"/> nieusunięte i opublikowane w języku wersji.</param>
    public static Result<Done> CheckLessonsPublished(CourseVersion version, IReadOnlySet<Guid> published)
    {
        var missing = LessonContents(version).Where(id => !published.Contains(id)).Order().ToList();
        return missing.Count == 0
            ? Done.Value
            : Failure.Conflict(CatalogErrorCodes.LessonNotPublished,
                $"Lekcje nie mają opublikowanej wersji w języku '{version.Language}' albo są usunięte.", "contentIds", missing);
    }
}
