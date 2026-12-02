using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Dictionaries;

public sealed record TermInput([property: ContractRequired] string? Name, [property: ContractRequired] string? Definition);
