using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.UpsertExperience;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertExperience(ExperienceCode? Code, ExperienceInput Input) : ICommand<Result<Upserted<ExperienceDto>>>, IRerunnableCommand;
