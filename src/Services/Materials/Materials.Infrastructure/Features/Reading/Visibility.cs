using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal static class Visibility
{
    public static IQueryable<ContentVersion> VisibleContentVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.IndexableContentVersions(reader.Language).Where(v => v.Experiences.Any(e => e.Code == reader.Experience));

    public static IQueryable<ContentVersion> IndexableContentVersions(this MaterialsDbContext db, LanguageCode language)
        => from v in db.ContentVersions.AsNoTracking()
           join c in db.Contents on v.ContentId equals c.Id
           where !c.IsDeleted && v.State == VersionState.Published && v.Language == language
           select v;

    public static IQueryable<CourseVersion> VisibleCourseVersions(this MaterialsDbContext db, ReaderContext reader)
        => from v in db.CourseVersions.AsNoTracking()
           join c in db.Courses on v.CourseId equals c.Id
           where !c.IsDeleted
                 && v.State == VersionState.Published
                 && v.Language == reader.Language
                 && v.Experiences.Any(e => e.Code == reader.Experience)
           select v;

    public static IQueryable<ContentVersion> OnceVisibleContentVersions(this MaterialsDbContext db, ReaderContext reader)
        => db.ContentVersions.AsNoTracking()
            .Where(v => v.Language == reader.Language && v.PublishedAt != null && v.Experiences.Any(e => e.Code == reader.Experience));

    public static IQueryable<ContentId> VisibleContentIds(this MaterialsDbContext db, ReaderContext reader)
        => db.VisibleContentVersions(reader).Select(v => v.ContentId);
}
