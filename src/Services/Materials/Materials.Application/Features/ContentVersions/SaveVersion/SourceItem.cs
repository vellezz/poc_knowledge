using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>Pozycja bibliografii; <see cref="Code"/> to cel odnośnika <c>cite:</c>.</summary>
public sealed record SourceItem([property: ContractRequired] string Code, [property: ContractRequired] string Text, string? Url, string? Doi);
