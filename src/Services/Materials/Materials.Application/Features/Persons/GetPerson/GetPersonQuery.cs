using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Persons.GetPerson;

public sealed record GetPersonQuery(string? Code, string? Language) : IRequest<Result<DictionariesPersonDto>>;
