using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.SearchContents;

public sealed record SearchContentsQuery(
    ExperienceCode? Experience, LanguageCode? Language, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;
