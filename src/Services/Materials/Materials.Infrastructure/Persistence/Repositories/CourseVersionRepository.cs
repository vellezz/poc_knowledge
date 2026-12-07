using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class CourseVersionRepository(MaterialsDbContext db)
    : EditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>(db), ICourseVersionRepository
{
    protected override CourseId SubjectOf(CourseVersion version) => version.CourseId;

    protected override IQueryable<CourseVersion> Of(CourseId subjectId) => Versions.Where(v => v.CourseId == subjectId);

    protected override IQueryable<CourseVersion> WithCollections(IQueryable<CourseVersion> versions)
        => versions.Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.References).Include(v => v.Media)
            .Include(v => v.Modules).ThenInclude(m => m.Lessons).AsSplitQuery();
}
