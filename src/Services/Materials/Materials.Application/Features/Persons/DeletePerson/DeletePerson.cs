using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.DeletePerson;

public sealed record DeletePerson(DictionaryCode? Code, LanguageCode? Language) : ICommand;
