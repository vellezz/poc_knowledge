namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

/// <summary>Stan wersji materiału po zapisie tego żądania: numer, stan, <c>PublishedAt</c>, <c>rowVersion</c>, treść i nieaktualność (D7).</summary>
public sealed record WrittenVersion(
    Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, string BodyMarkdown, bool IsStale);
