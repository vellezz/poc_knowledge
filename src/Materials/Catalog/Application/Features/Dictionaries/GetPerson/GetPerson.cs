using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record GetPerson(string Code, string Language) : IRequest<Result<PersonDto>>;
