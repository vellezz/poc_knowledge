using Materials.Catalog.Domain.Contents;
namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Pozycja bibliografii wersji; <see cref="Code"/> to cel odnośnika <c>cite:</c> w treści.</summary>
public sealed record SourceEntry(string Code, string Text, string? Url, string? Doi);
