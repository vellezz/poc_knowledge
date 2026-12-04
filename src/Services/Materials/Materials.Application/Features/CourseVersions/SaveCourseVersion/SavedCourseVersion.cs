using Materials.Application.Editorial;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SavedCourseVersion(WrittenVersion Version, string BodyMarkdown, bool IsStale);
