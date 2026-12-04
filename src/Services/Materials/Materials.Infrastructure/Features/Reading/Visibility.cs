using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal static class Visibility
{
    public static IQueryable<ContentVersion> VisibleContentVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.IndexableContentVersions(reader.Language).Where(v => v.Experiences.Any(e => e.Code == reader.Experience));

    public static IQueryable<ContentVersion> IndexableContentVersions(this MaterialsDbContext db, LanguageCode language)
        => db.ContentVersions.AsNoTracking().Where(v => v.State == VersionState.Published && v.Language == language);

    public static IQueryable<CourseVersion> VisibleCourseVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.IndexableCourseVersions(reader.Language).Where(v => v.Experiences.Any(e => e.Code == reader.Experience));

    public static IQueryable<CourseVersion> IndexableCourseVersions(this MaterialsDbContext db, LanguageCode language)
        => db.CourseVersions.AsNoTracking().Where(v => v.State == VersionState.Published && v.Language == language);

    // Includes versions of deleted materials: a deletion has to reach the client as a removal.
    public static IQueryable<ContentVersion> OnceVisibleContentVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.ContentVersions.AsNoTracking().IgnoreQueryFilters()
            .Where(v => v.Language == reader.Language && v.PublishedAt != null && v.Experiences.Any(e => e.Code == reader.Experience));

    // Includes versions of deleted courses, for the same reason.
    public static IQueryable<CourseVersion> OnceVisibleCourseVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.CourseVersions.AsNoTracking().IgnoreQueryFilters()
            .Where(v => v.Language == reader.Language && v.PublishedAt != null && v.Experiences.Any(e => e.Code == reader.Experience));

    public static IQueryable<ContentId> VisibleContentIds(this MaterialsDbContext db, ReaderContext reader)
        => db.VisibleContentVersions(reader).Select(v => v.ContentId);

    public static IQueryable<CourseId> VisibleCourseIds(this MaterialsDbContext db, ReaderContext reader)
        => db.VisibleCourseVersions(reader).Select(v => v.CourseId);
}
