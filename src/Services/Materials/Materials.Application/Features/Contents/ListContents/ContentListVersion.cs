namespace Materials.Application.Features.Contents.ListContents;

public sealed record ContentListVersion(
    Guid Id, string Language, int VersionNo, string State, string Title, IReadOnlyList<string> Experiences, DateOnly? ReviewDueAt, bool IsStale);
