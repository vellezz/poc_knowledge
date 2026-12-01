using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record DeleteTerm(string Code, string Language) : IRequest<Result<Done>>;
