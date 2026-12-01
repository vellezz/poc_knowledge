using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record GetPerson(string Code, string Language) : IRequest<Result<PersonDto>>;
