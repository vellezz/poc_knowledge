using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Languages.DeleteLanguage;

/// <summary>Usunięcie języka, o ile nie używają go wersje ani słowniki.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteLanguage(string Code) : ICommand;
