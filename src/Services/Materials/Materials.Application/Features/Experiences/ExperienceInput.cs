using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Experiences;

public sealed record ExperienceInput([property: ContractRequired] string? Name);
