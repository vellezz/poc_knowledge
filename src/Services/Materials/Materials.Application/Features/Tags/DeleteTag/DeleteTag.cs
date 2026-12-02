using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Tags.DeleteTag;

/// <summary>Usunięcie tagu w języku, o ile nie jest przypisany do wersji żywego materiału.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteTag(DictionaryCode? Code, LanguageCode? Language) : ICommand;
