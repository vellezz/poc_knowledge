using Materials.Domain.Common;

namespace Materials.Domain.Courses;

public interface ICourseRepository
{
    Task<Course?> GetAsync(CourseId id, CancellationToken ct);

    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    void Add(Course course);
}
