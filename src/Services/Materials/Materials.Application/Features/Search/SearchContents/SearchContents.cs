using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Search.SearchContents;

/// <summary>Wyszukiwanie materiałów (<c>GET /v1/catalog/search</c>).</summary>
public sealed record SearchContents(
    ReaderContext Reader, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;
