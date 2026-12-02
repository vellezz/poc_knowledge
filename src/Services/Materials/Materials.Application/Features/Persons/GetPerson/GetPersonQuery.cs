using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Persons.GetPerson;

public sealed record GetPersonQuery(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesPersonDto>>;
