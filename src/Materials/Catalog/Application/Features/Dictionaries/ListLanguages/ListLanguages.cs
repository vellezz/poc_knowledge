using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
