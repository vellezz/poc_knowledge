using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingTagDto")]
public sealed record TagDto(string Code, string Name);
