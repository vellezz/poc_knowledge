using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Persons.DeletePerson;

public sealed record DeletePersonCommand(DictionaryCode? Code, LanguageCode? Language) : ICommand;
