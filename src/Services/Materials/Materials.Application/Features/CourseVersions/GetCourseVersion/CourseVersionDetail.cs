namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

public sealed record CourseVersionDetail(
    Guid Id, Guid CourseId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, DateTimeOffset? PublishAt, string? PublishBy,
    Guid? SourceVersionId, bool IsStale,
    string BodyMarkdown, string BodyJson, string BodyText, int BodyFormatVersion, int BodySchemaVersion,
    string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<CourseModuleDto> Modules, IReadOnlyList<string> MediaCodes);
