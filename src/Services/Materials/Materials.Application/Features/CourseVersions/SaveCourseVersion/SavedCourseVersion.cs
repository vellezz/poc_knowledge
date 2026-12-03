namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SavedCourseVersion(WrittenCourseVersion Version, bool IsStale);
