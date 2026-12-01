using System.Linq.Expressions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class CourseVersionRepository(CatalogWriteDbContext db)
    : EditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>(db), ICourseVersionRepository
{
    protected override DbSet<CourseVersion> Versions => Db.CourseVersions;

    protected override Expression<Func<CourseVersion, bool>> ById(CourseVersionId id) => v => v.Id == id;

    protected override Expression<Func<CourseVersion, bool>> ByIds(IReadOnlyCollection<CourseVersionId> ids) => v => ids.Contains(v.Id);

    protected override Expression<Func<CourseVersion, bool>> OfParent(CourseId parentId) => v => v.CourseId == parentId;

    protected override Expression<Func<CourseVersion, bool>> InLine(CourseId parentId, LanguageCode language)
        => v => v.CourseId == parentId && v.Language == language;

    protected override Expression<Func<CourseVersion, bool>> PeersOf(CourseVersion version)
    {
        var (courseId, language, id) = (version.CourseId, version.Language, version.Id);
        return v => v.CourseId == courseId && v.Language == language && v.Id != id;
    }

    protected override IQueryable<CourseVersion> WithCollections(IQueryable<CourseVersion> query)
        => query.Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons).AsSplitQuery();
}
