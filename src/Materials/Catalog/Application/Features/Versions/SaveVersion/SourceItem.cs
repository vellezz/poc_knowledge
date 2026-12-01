namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Pozycja bibliografii; <see cref="Code"/> to cel odnośnika <c>cite:</c>.</summary>
public sealed record SourceItem(string Code, string Text, string? Url, string? Doi);
