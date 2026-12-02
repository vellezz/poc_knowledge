using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Terms;

public sealed record TermInput([property: ContractRequired] string? Name, [property: ContractRequired] string? Definition);
