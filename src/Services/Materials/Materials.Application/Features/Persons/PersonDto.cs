using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Persons;

[ContractName("DictionariesPersonDto")]
public sealed record PersonDto(string Code, string Language, string Name, string? Title, string? Bio, string? PhotoMediaCode);
