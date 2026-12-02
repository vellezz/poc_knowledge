using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record UpsertTerm(string Code, string Language, TermInput Input) : IRequest<Result<Upserted<TermDto>>>;
