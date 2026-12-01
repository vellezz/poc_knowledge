namespace Materials.Catalog.Application.Contents;

public sealed record ContentDetail(
    Guid Id, string Slug, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentVersionSummary> Versions);

public sealed record ContentVersionSummary(
    Guid Id, string Language, int VersionNo, string State, string Title, bool IsMajorChange,
    DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, Guid? SourceVersionId, bool IsStale);

public sealed record ContentListItem(
    Guid Id, string Slug, string Type, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ContentListVersion> Versions);

public sealed record ContentListVersion(Guid Id, string Language, int VersionNo, string State, string Title);
