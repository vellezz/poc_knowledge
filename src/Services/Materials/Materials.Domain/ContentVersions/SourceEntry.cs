using Materials.Domain.Contents;
namespace Materials.Domain.ContentVersions;

/// <summary>Pozycja bibliografii wersji; <see cref="Code"/> to cel odnośnika <c>cite:</c> w treści.</summary>
public sealed record SourceEntry(string Code, string Text, string? Url, string? Doi);
