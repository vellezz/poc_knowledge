using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record DeleteTerm(string Code, string Language) : IRequest<Result<Done>>;
