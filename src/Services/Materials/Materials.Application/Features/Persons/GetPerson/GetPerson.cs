using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Persons.GetPerson;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetPerson(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesPersonDto>>;
