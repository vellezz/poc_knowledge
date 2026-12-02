using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.UpsertExperience;

/// <summary>Utworzenie albo zmiana nazwy experience (<c>PUT /v1/editorial/experiences/{code}</c>). <paramref name="Code"/> <c>null</c>: kod z adresu w złym formacie (422).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertExperience(ExperienceCode? Code, ExperienceInput Input) : ICommand<Result<Upserted<ExperienceDto>>>, IRerunnableCommand;
