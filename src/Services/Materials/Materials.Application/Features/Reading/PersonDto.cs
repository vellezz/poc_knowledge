using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingPersonDto")]
public sealed record PersonDto(string Code, string Name, string? Title, string? Bio, string? PhotoMediaCode, string Role);
