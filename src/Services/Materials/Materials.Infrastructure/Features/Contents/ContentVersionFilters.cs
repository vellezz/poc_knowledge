using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;

namespace Materials.Infrastructure.Features.Contents;

internal static class ContentVersionFilters
{
    /// <summary>The rule of <see cref="TranslationStaleness"/> for versions that are not withdrawn.</summary>
    public static IQueryable<ContentVersion> WhereStale(this IQueryable<ContentVersion> versions, MaterialsDbContext db)
        => versions.Where(v => v.State != VersionState.Withdrawn && db.ContentVersions.Any(source => source.Id == v.SourceVersionId
            && db.ContentVersions.Any(newer => newer.ContentId == v.ContentId && newer.Language == source.Language
                && newer.VersionNo.CompareTo(source.VersionNo) > 0 && newer.IsMajorChange
                && (newer.State == VersionState.Published || newer.State == VersionState.Withdrawn))));

    /// <summary>Versions somebody has to do something about: not published yet, past the review date or translated from an older text.</summary>
    public static IQueryable<ContentVersion> WhereWaiting(this IQueryable<ContentVersion> versions, MaterialsDbContext db, TimeProvider clock)
    {
        var stale = db.ContentVersions.WhereStale(db);
        var overdue = db.ContentVersions.WhereReviewOverdue(clock);
        return versions.Where(v => v.State == VersionState.Draft || v.State == VersionState.InReview || v.State == VersionState.Approved
            || stale.Any(one => one.Id == v.Id) || overdue.Any(one => one.Id == v.Id));
    }

    /// <summary>The rule of the review-due list.</summary>
    public static IQueryable<ContentVersion> WhereReviewOverdue(this IQueryable<ContentVersion> versions, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return versions.Where(v => v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= today);
    }
}
