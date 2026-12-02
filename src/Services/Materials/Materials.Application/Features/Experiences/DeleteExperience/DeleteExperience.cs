using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.DeleteExperience;

public sealed record DeleteExperience(ExperienceCode? Code) : ICommand;
