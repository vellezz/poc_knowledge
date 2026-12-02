using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingTagDto")]
public sealed record TagDto(string Code, string Name);
