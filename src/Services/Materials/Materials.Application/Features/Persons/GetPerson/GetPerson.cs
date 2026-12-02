using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Persons.GetPerson;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetPerson(string Code, string Language) : IRequest<Result<PersonDto>>;
