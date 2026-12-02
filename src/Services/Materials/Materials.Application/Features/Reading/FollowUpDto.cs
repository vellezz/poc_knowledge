using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingFollowUpDto")]
public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role);
