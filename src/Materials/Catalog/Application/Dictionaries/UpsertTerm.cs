using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record UpsertTerm(string Code, string Language, TermInput Input) : IRequest<Result<Upserted<TermDto>>>;
