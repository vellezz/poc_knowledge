using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.UpsertPerson;

public sealed record UpsertPersonCommand(DictionaryCode? Code, LanguageCode? Language, PersonInput Input) : ICommand<Result<Upserted<DictionariesPersonDto>>>;
