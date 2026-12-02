using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record FollowUpItem([property: ContractRequired] string Kind, [property: ContractRequired] string Code, string? Label, string? Role, bool RequiredForCompletion);
