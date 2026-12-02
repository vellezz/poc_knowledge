using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Dictionaries;

public sealed record TagInput([property: ContractRequired] string? Name);
