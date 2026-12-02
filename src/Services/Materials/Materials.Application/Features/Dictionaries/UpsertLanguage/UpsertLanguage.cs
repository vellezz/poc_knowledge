using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record UpsertLanguage(string Code, LanguageInput Input) : IRequest<Result<Upserted<LanguageDto>>>;
