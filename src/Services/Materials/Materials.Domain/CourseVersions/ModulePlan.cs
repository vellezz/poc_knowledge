using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

public sealed record ModulePlan(string Title, IReadOnlyList<ContentId> Lessons);
