using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Experiences.DeleteExperience;

/// <summary>Usunięcie experience, o ile nie używa go żadna wersja materiału ani kursu. <paramref name="Code"/> <c>null</c>: kod z adresu w złym formacie.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteExperience(ExperienceCode? Code) : ICommand;
