using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
