using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Dictionaries;

public sealed record LanguageInput([property: ContractRequired] string? Name, [property: ContractRequired] string? Collation);
