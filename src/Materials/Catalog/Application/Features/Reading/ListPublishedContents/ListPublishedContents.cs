using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Lista materiałów czytelnika (<c>GET /v1/catalog/contents</c>).</summary>
public sealed record ListPublishedContents(ReaderContext Reader, ContentListQuery Query) : IRequest<Result<Page<ContentSummary>>>;
