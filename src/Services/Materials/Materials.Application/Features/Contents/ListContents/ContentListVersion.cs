namespace Materials.Application.Features.Contents.ListContents;

public sealed record ContentListVersion(
    Guid Id, string Language, int VersionNo, string State, string Title, string? Summary, IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, DateOnly? ReviewDueAt, bool IsStale,
    DateTimeOffset? PublishAt);
