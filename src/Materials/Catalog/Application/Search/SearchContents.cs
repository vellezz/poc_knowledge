using Materials.Catalog.Application.Reading;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Search;

/// <summary>Wyszukiwanie materiałów (<c>GET /v1/search</c>).</summary>
public sealed record SearchContents(
    ReaderContext Reader, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;
