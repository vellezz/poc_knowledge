using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingTermDto")]
public sealed record TermDto(string Code, string Name, string Definition);
