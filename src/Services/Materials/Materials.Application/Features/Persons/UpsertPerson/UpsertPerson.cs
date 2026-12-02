using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.UpsertPerson;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertPerson(DictionaryCode? Code, LanguageCode? Language, PersonInput Input) : ICommand<Result<Upserted<DictionariesPersonDto>>>, IRerunnableCommand;
