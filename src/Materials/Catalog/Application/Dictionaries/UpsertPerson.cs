using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record UpsertPerson(string Code, string Language, PersonInput Input) : IRequest<Result<Upserted<PersonDto>>>;
