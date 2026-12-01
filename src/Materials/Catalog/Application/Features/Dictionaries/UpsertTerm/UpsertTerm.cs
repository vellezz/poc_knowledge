using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record UpsertTerm(string Code, string Language, TermInput Input) : IRequest<Result<Upserted<TermDto>>>;
