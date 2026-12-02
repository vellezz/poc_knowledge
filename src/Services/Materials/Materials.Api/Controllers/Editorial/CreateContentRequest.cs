using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia materiału.</summary>
/// <param name="Slug">Slug materiału.</param>
/// <param name="Type">Typ materiału.</param>
public sealed record CreateContentRequest([property: ContractRequired] string? Slug, [property: ContractRequired] string? Type);
