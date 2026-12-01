using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record UpsertLanguage(string Code, LanguageInput Input) : IRequest<Result<Upserted<LanguageDto>>>;
