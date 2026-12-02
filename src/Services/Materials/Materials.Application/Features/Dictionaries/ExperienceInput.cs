using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Dictionaries;

public sealed record ExperienceInput([property: ContractRequired] string? Name);
