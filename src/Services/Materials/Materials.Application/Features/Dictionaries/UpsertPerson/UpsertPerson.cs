using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record UpsertPerson(string Code, string Language, PersonInput Input) : IRequest<Result<Upserted<PersonDto>>>;
