using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record DeleteLanguage(string Code) : IRequest<Result<Done>>;
