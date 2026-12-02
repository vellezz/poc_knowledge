using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Tags;

[ContractName("DictionariesTagDto")]
public sealed record TagDto(string Code, string Language, string Name);
