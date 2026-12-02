using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SourceItem([property: ContractRequired] string Code, [property: ContractRequired] string Text, string? Url, string? Doi);
