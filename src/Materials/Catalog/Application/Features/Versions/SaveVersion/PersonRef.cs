using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Osoba w podpisie wersji; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonRef([property: ContractRequired] string PersonCode, [property: ContractRequired] string Role);
