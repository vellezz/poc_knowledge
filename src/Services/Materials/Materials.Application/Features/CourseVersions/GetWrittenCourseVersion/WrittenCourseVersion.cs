namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

/// <summary>Stan wersji kursu po zapisie tego żądania: numer, stan, <c>PublishedAt</c>, <c>rowVersion</c> i nieaktualność (D7).</summary>
public sealed record WrittenCourseVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, bool IsStale);
