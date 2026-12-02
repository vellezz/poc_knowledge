using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Terms;

[ContractName("DictionariesTermDto")]
public sealed record TermDto(string Code, string Language, string Name, string Definition, DateTimeOffset UpdatedAt);
