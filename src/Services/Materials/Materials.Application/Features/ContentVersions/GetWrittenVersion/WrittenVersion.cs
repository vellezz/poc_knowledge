namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

public sealed record WrittenVersion(
    Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, string BodyMarkdown, bool IsStale);
