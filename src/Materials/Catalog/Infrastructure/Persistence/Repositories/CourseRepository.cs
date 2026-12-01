using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class CourseRepository(CatalogWriteDbContext db) : ICourseRepository
{
    public async Task<Course?> FindAsync(CourseId id, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);
        return course is null ? null : db.Enlist(course);
    }

    public Task<bool> ExistsAsync(CourseId id, CancellationToken ct) => db.Courses.AnyAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => db.Courses.AnyAsync(c => c.Slug == slug, ct);

    public void Add(Course course) => db.Courses.Add(course);

    public async Task<bool> TouchAsync(CourseId id, DateTimeOffset now, CancellationToken ct)
        => await db.Courses.Where(c => c.Id == id && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, now), ct) > 0;

    public Task<bool> LockSharedAsync(CourseId id, CancellationToken ct)
        => ParentLock.AcquireSharedAsync<Course>(db, id.Value, nameof(Course.Id), nameof(Course.IsDeleted), ct);

    public async Task<bool> TryClaimDeletionAsync(CourseId id, DateTimeOffset now, CancellationToken ct)
        => await db.Courses.Where(c => c.Id == id && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.UpdatedAt, now), ct) > 0;
}
