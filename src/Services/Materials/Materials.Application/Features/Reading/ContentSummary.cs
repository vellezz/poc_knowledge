namespace Materials.Application.Features.Reading;

public sealed record ContentSummary(Guid Id, string Slug, string Type, Guid VersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<ReadingTagDto> Tags, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline);
