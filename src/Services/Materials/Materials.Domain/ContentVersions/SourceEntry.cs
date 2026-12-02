using Materials.Domain.Contents;
namespace Materials.Domain.ContentVersions;

public sealed record SourceEntry(string Code, string Text, string? Url, string? Doi);
