using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;

namespace Materials.Infrastructure.Features.Courses;

internal static class CourseVersionFilters
{
    /// <summary>Versions somebody has to do something about: not published yet, past the review date or translated from an older text.</summary>
    public static IQueryable<CourseVersion> WhereWaiting(this IQueryable<CourseVersion> versions, MaterialsDbContext db, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return versions.Where(v => v.State == VersionState.Draft || v.State == VersionState.InReview || v.State == VersionState.Approved
            || (v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= today)
            || (v.State == VersionState.Published && db.CourseVersions.Any(source => source.Id == v.SourceVersionId
                && db.CourseVersions.Any(newer => newer.CourseId == v.CourseId && newer.Language == source.Language
                    && newer.VersionNo.CompareTo(source.VersionNo) > 0 && newer.IsMajorChange
                    && (newer.State == VersionState.Published || newer.State == VersionState.Withdrawn)))));
    }
}
