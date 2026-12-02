using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

internal static class Visibility
{
    public static IQueryable<ContentVersionRow> VisibleContentVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.IndexableContentVersions(reader.Language)
           where db.ContentVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    public static IQueryable<ContentVersionRow> IndexableContentVersions(this MaterialsReadDbContext db, LanguageCode language)
        => from v in db.ContentVersions
           join c in db.Contents on v.ContentId equals c.Id
           where v.State == VersionState.Published && v.Language == language
           select v;

    public static IQueryable<CourseVersionRow> VisibleCourseVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.CourseVersions
           join c in db.Courses on v.CourseId equals c.Id
           where v.State == VersionState.Published
                 && v.Language == reader.Language
                 && db.CourseVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    public static IQueryable<ContentVersionRow> OnceVisibleContentVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.ContentVersions
           where v.Language == reader.Language
                 && v.PublishedAt != null
                 && db.ContentVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    public static IQueryable<Guid> VisibleContentIds(this MaterialsReadDbContext db, ReaderContext reader)
        => db.VisibleContentVersions(reader).Select(v => v.ContentId);
}
