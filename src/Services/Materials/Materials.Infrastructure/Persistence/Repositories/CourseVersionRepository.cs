using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Features.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class CourseVersionRepository(MaterialsDbContext db) : ICourseVersionRepository
{
    public Task<CourseVersion?> GetAsync(CourseVersionId id, CancellationToken ct) => WithModules().SingleOrDefaultAsync(v => v.Id == id, ct);

    public async Task<CourseVersion?> GetForRevisionAsync(CourseVersionId id, byte[] expectedRowVersion, CancellationToken ct)
    {
        var version = await GetAsync(id, ct);
        if (version is null) return null;
        var entry = db.Entry(version);
        // The row is written even when only its child rows change, so every revision is checked against If-Match and gets a new row version.
        entry.State = EntityState.Modified;
        entry.Property(v => v.RowVersion).OriginalValue = expectedRowVersion;
        return version;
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

    public Task<bool> IsStaleAsync(CourseVersion version, CancellationToken ct)
        => StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId?.Value, ct);

    public void Add(CourseVersion version) => db.CourseVersions.Add(version);

    private IQueryable<CourseVersion> WithModules()
        => db.CourseVersions.Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons).AsSplitQuery();
}
