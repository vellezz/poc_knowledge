using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.Courses;

/// <summary>Wersje kursów: operacje wspólne z wersjami materiałów (<see cref="IEditorialVersionRepository{TVersion, TId, TParentId}"/>).</summary>
public interface ICourseVersionRepository : IEditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>;
