using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Persons.GetPerson;

public sealed record GetPerson(string Code, string Language) : IRequest<Result<PersonDto>>;
