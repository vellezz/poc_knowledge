using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.DeletePerson;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeletePerson(DictionaryCode? Code, LanguageCode? Language) : ICommand;
