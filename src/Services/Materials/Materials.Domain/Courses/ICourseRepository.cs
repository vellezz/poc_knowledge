using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;

namespace Materials.Domain.Courses;

/// <summary>Kursy: operacje wspólne z materiałami (<see cref="IEditorialParentRepository{TParent, TParentId}"/>).</summary>
public interface ICourseRepository : IEditorialParentRepository<Course, CourseId>;
