using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.UpsertExperience;

public sealed record UpsertExperienceCommand(ExperienceCode? Code, ExperienceInput Input) : ICommand<Result<Upserted<ExperienceDto>>>;
