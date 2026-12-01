using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record GetTerm(string Code, string Language) : IRequest<Result<TermDto>>;
