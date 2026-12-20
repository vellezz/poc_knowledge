using Materials.Domain.CourseVersions;

namespace Materials.Domain.Courses;

public sealed record CourseDuplicate(Course Course, CourseVersion Draft);
