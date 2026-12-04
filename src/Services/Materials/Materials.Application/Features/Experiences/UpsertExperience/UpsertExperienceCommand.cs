using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Experiences.UpsertExperience;

public sealed record UpsertExperienceCommand(string? Code, ExperienceInput Input) : ICommand<Result<Upserted<ExperienceDto>>>;
