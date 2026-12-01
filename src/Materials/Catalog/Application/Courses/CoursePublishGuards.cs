using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Courses;

/// <summary>
/// Blokady publikacji wersji kursu, sprawdzane w kolejności: experience, lekcje (kurs ma lekcje, a każdy moduł ma
/// co najmniej jedną), a na końcu opublikowanie wszystkich lekcji w języku wersji. Porażka to 409.
/// </summary>
internal static class CoursePublishGuards
{
    /// <param name="version">Wersja z experience i modułami z lekcjami (bez śledzenia).</param>
    public static async Task<Failure?> CheckAsync(CatalogDbContext db, CourseVersion version, CancellationToken ct)
    {
        if (version.Experiences.Count == 0)
        {
            return Failure.Conflict(CatalogErrors.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");
        }

        if (version.Modules.Count == 0 || version.Modules.Any(m => m.Lessons.Count == 0))
        {
            return Failure.Conflict(CatalogErrors.LessonsRequired, "Publikacja wymaga co najmniej jednej lekcji w każdym module.");
        }

        var contentIds = version.Modules.SelectMany(m => m.Lessons).Select(l => l.ContentId).Distinct().ToList();
        var published = await db.ContentVersions.AsNoTracking()
            .Where(v => contentIds.Contains(v.ContentId) && v.Language == version.Language && v.State == VersionState.Published && !v.Content.IsDeleted)
            .Select(v => v.ContentId).Distinct().ToListAsync(ct);
        var missing = contentIds.Except(published).Order().ToList();
        return missing.Count == 0
            ? null
            : Failure.Conflict(CatalogErrors.LessonNotPublished,
                $"Lekcje nie mają opublikowanej wersji w języku '{version.Language}' albo są usunięte.", "contentIds", missing);
    }
}
