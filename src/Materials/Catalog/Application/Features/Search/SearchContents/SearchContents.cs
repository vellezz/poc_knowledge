using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Search;

/// <summary>Wyszukiwanie materiałów (<c>GET /v1/catalog/search</c>).</summary>
public sealed record SearchContents(
    ReaderContext Reader, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;
