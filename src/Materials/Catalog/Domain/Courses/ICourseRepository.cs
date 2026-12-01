using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.Courses;

/// <summary>Kursy: operacje wspólne z materiałami (<see cref="IEditorialParentRepository{TParent, TParentId}"/>).</summary>
public interface ICourseRepository : IEditorialParentRepository<Course, CourseId>;
