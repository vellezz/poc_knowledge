namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

public sealed record CourseVersionDetail(
    Guid Id, Guid CourseId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, bool IsMajorChange,
    Guid? SourceVersionId, bool IsStale, string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<CoursesCourseModuleDto> Modules);
