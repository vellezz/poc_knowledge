using Materials.Domain.Courses;
using Materials.Domain.Workflow;

namespace Materials.Domain.CourseVersions;

public interface ICourseVersionRepository : IEditorialVersionRepository<CourseVersion, CourseVersionId, CourseId>;
