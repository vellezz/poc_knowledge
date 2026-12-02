using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Experiences.UpsertExperience;

/// <summary>Utworzenie albo zmiana nazwy experience (<c>PUT /v1/editorial/experiences/{code}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertExperience(string Code, ExperienceInput Input) : ICommand<Result<Upserted<ExperienceDto>>>, IRerunnableCommand;
