using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record DeleteLanguage(string Code) : IRequest<Result<Done>>;
