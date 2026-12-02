using Materials.Application.Features.ContentVersions.SaveVersion;

namespace Materials.Application.Features.ContentVersions.GetVersion;

public sealed record VersionDetail(
    Guid Id, Guid ContentId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, bool IsMajorChange,
    Guid? SourceVersionId, bool IsStale,
    int? CompletionPercent, int? CompletionMinSec,
    string BodyMarkdown, string BodyJson, string BodyText, int BodyFormatVersion, int BodySchemaVersion,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<VersionPersonDto> Persons, IReadOnlyList<SourceItem> Sources, IReadOnlyList<VersionsFollowUpDto> FollowUps,
    IReadOnlyList<ReferenceDto> References, IReadOnlyList<string> MediaCodes, IReadOnlyList<string> RequiredQuizCodes);
