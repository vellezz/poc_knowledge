namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

public sealed record WrittenCourseVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, bool IsStale);
