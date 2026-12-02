using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Experiences.DeleteExperience;

/// <summary>Usunięcie experience, o ile nie używa go żadna wersja materiału ani kursu.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteExperience(string Code) : ICommand;
