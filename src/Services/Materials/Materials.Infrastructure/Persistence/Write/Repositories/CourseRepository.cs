using Materials.Domain.Common;
using Materials.Domain.Courses;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class CourseRepository(MaterialsWriteDbContext db) : ICourseRepository
{
    public Task<Course?> GetAsync(CourseId id, CancellationToken ct) => db.Courses.SingleOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => db.Courses.AnyAsync(c => c.Slug == slug, ct);

    public void Add(Course course) => db.Courses.Add(course);
}
