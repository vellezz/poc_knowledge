using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Tags;

public sealed record TagInput([property: ContractRequired] string? Name);
