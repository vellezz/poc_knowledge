using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Courses;

/// <summary>Porażki kursu.</summary>
public static class CourseErrors
{
    public static Failure NotFound(Guid courseId) => Failure.NotFound($"Kurs {courseId} nie istnieje.");

    public static Failure SlugTaken(Slug slug) => Failure.Conflict(CatalogErrorCodes.SlugTaken, $"Slug '{slug}' jest już zajęty.");
}
