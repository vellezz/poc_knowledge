using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record UpsertLanguage(string Code, LanguageInput Input) : IRequest<Result<Upserted<LanguageDto>>>;
