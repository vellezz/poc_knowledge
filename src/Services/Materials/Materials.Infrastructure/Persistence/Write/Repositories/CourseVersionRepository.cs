using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class CourseVersionRepository(MaterialsWriteDbContext db) : ICourseVersionRepository
{
    public async Task<CourseVersion?> GetAsync(CourseVersionId id, CancellationToken ct)
    {
        // Wersja i żywość kursu to dwa odczyty, nie złączenie.
        var version = await WithModules().SingleOrDefaultAsync(v => v.Id == id, ct);
        return version is not null && await db.Courses.AnyAsync(c => c.Id == version.CourseId && !c.IsDeleted, ct) ? version : null;
    }

    public Task<CourseVersion?> FindPublishedAsync(CourseId courseId, LanguageCode language, CancellationToken ct)
        => WithModules().SingleOrDefaultAsync(v => v.CourseId == courseId && v.Language == language && v.State == VersionState.Published, ct);

    public async Task<IReadOnlyList<CourseVersion>> ListPublishedAsync(CourseId courseId, CancellationToken ct)
        => await db.CourseVersions.Where(v => v.CourseId == courseId && v.State == VersionState.Published).ToListAsync(ct);

    public async Task<VersionLine> GetLineAsync(CourseId courseId, LanguageCode language, CancellationToken ct)
    {
        var openStates = EditorialVersion<CourseVersionId>.OpenStates;
        var line = await db.CourseVersions.AsNoTracking().Where(v => v.CourseId == courseId && v.Language == language)
            .Select(v => new { v.VersionNo, IsOpen = openStates.Contains(v.State) }).ToListAsync(ct);
        return new VersionLine(line.Count == 0 ? null : VersionNo.FromTrusted(line.Max(v => v.VersionNo.Value)), line.Any(v => v.IsOpen));
    }

    public void Add(CourseVersion version) => db.CourseVersions.Add(version);

    private IQueryable<CourseVersion> WithModules()
        => db.CourseVersions.Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons).AsSplitQuery();
}
