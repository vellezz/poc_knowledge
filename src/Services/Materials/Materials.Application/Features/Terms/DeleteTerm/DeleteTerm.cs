using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Terms.DeleteTerm;

/// <summary>Miękkie usunięcie pojęcia w języku, o ile nie jest używane w opublikowanej wersji materiału.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteTerm(string Code, string Language) : ICommand;
