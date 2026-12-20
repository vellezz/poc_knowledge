using Materials.Domain.Common;
using Materials.Domain.Courses;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class CourseRepository(MaterialsDbContext db) : ICourseRepository
{
    public Task<Course?> GetAsync(CourseId id, CancellationToken ct) => db.Courses.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<Course?> GetDeletedAsync(CourseId id, CancellationToken ct)
        => db.Courses.IgnoreQueryFilters().SingleOrDefaultAsync(c => c.Id == id && c.IsDeleted, ct);

    public void Add(Course course) => db.Courses.Add(course);
}
