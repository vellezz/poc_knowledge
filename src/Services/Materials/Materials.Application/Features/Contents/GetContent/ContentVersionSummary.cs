namespace Materials.Application.Features.Contents.GetContent;

public sealed record ContentVersionSummary(
    Guid Id, string Language, int VersionNo, string State, string Title, bool IsMajorChange,
    DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, Guid? SourceVersionId, bool IsStale);
