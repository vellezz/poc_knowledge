using Materials.Domain.Common;
using Materials.Domain.Courses;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class CourseRepository(MaterialsDbContext db) : ICourseRepository
{
    public Task<Course?> GetAsync(CourseId id, CancellationToken ct) => db.Courses.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug, ct);

    public void Add(Course course) => db.Courses.Add(course);
}
