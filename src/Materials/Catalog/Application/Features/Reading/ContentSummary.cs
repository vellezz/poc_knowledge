namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Materiał na liście: dane opublikowanej wersji w języku żądania (identyfikatory zewnętrzne jako base62, D19).</summary>
public sealed record ContentSummary(Guid Id, string Slug, string Type, Guid VersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<TagDto> Tags, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline);
