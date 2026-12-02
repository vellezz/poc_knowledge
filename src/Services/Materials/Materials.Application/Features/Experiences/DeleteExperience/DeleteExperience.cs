using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.DeleteExperience;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteExperience(ExperienceCode? Code) : ICommand;
