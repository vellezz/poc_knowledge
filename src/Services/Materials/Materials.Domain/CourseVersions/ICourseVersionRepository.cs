using Materials.Domain.Courses;
using Materials.Domain.Workflow;

namespace Materials.Domain.CourseVersions;

/// <summary>Wersje kursów: operacje wspólne z wersjami materiałów (<see cref="IEditorialVersionRepository{TVersion, TId, TParentId}"/>).</summary>
public interface ICourseVersionRepository : IEditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>;
