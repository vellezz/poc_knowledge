namespace Materials.Catalog.Api.Editorial;

/// <summary>Ciało tworzenia materiału.</summary>
/// <param name="Slug">Slug materiału.</param>
/// <param name="Type">Typ materiału.</param>
public sealed record CreateContentRequest(string? Slug, string? Type);
