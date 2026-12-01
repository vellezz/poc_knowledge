using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>Wersje kursów: operacje wspólne z wersjami materiałów (<see cref="IEditorialVersionRepository{TVersion, TId, TParentId}"/>).</summary>
public interface ICourseVersionRepository : IEditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>;
