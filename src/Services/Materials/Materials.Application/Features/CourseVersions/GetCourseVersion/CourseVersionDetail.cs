namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

/// <summary>Wersja kursu dla panelu: pola, experience, tagi, moduły z lekcjami w kolejności, <c>rowVersion</c> (base64) i <c>isStale</c>.</summary>
public sealed record CourseVersionDetail(
    Guid Id, Guid CourseId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, bool IsMajorChange,
    Guid? SourceVersionId, bool IsStale, string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<CourseModuleDto> Modules);
