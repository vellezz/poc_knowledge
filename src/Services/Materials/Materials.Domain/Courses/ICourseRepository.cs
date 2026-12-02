using Materials.Domain.Common;

namespace Materials.Domain.Courses;

/// <summary>Kursy. Odczyty do zmiany są śledzone; zapisuje jednostka pracy.</summary>
public interface ICourseRepository
{
    /// <summary>Żywy kurs do zmiany; usunięty albo nieistniejący to <c>null</c>.</summary>
    Task<Course?> GetAsync(CourseId id, CancellationToken ct);

    /// <summary>Czy slug jest zajęty, także przez usunięty kurs.</summary>
    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    void Add(Course course);
}
