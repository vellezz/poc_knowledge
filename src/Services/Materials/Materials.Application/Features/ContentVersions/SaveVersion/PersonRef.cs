using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record PersonRef([property: ContractRequired] string PersonCode, [property: ContractRequired] string Role);
