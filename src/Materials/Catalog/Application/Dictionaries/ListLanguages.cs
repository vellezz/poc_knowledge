using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
