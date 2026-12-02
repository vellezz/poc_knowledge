using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>Osoba w podpisie wersji; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonRef([property: ContractRequired] string PersonCode, [property: ContractRequired] string Role);
