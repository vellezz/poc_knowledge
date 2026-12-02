using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.DeletePerson;

/// <summary>Usunięcie osoby w języku, o ile nie jest przypisana do wersji żywego materiału.</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeletePerson(DictionaryCode? Code, LanguageCode? Language) : ICommand;
