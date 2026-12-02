using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.DeleteExperience;

public sealed record DeleteExperienceCommand(ExperienceCode? Code) : ICommand;
