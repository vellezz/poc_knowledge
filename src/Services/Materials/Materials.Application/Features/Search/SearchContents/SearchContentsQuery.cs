using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SearchContents;

public sealed record SearchContentsQuery(
    string? Experience, string? Language, string? Q, string? Kind, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<Page<SearchItem>>>;
