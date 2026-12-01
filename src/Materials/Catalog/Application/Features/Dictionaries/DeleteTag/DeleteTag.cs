using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record DeleteTag(string Code, string Language) : IRequest<Result<Done>>;
