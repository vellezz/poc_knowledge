using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Pozycja bibliografii; <see cref="Code"/> to cel odnośnika <c>cite:</c>.</summary>
public sealed record SourceItem([property: ContractRequired] string Code, [property: ContractRequired] string Text, string? Url, string? Doi);
