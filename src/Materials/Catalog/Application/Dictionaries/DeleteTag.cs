using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record DeleteTag(string Code, string Language) : IRequest<Result<Done>>;
