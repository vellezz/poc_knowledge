using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało tworzenia materiału.</summary>
/// <param name="Slug">Slug materiału.</param>
/// <param name="Type">Typ materiału.</param>
public sealed record CreateContentRequest([property: Required] string? Slug, [property: Required] string? Type);
