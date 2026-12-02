using Materials.Application.Features.ContentVersions.SaveVersion;

namespace Materials.Application.Features.ContentVersions.GetVersion;

/// <summary>
/// Wersja dla panelu: wszystkie pola z markdownem, kolekcje, spisy odwołań i mediów, <c>rowVersion</c> (base64)
/// i <c>isStale</c> (D7). Enumy jako tekst, identyfikatory zewnętrzne jako base62 (D19).
/// </summary>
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
    IReadOnlyList<VersionPersonDto> Persons, IReadOnlyList<SourceItem> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<ReferenceDto> References, IReadOnlyList<string> MediaCodes, IReadOnlyList<string> RequiredQuizCodes);
