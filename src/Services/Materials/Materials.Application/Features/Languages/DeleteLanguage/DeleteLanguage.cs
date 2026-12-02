using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.DeleteLanguage;

/// <summary>Usunięcie języka, o ile nie używają go wersje ani słowniki. <paramref name="Code"/> <c>null</c>: kod z adresu w złym formacie.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteLanguage(LanguageCode? Code) : ICommand;
