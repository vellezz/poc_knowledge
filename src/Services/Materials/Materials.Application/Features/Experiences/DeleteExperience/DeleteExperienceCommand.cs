using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Experiences.DeleteExperience;

public sealed record DeleteExperienceCommand(string? Code) : ICommand;
