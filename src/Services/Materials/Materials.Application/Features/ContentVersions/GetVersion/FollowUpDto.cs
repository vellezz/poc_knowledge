using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.GetVersion;

[ContractName("VersionsFollowUpDto")]
public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role, bool RequiredForCompletion, int Order);
