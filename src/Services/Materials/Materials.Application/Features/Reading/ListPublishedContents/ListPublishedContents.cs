using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

/// <summary>Lista materiałów czytelnika (<c>GET /v1/catalog/contents</c>).</summary>
public sealed record ListPublishedContents(ReaderContext Reader, ContentListQuery Query) : IRequest<Result<Page<ContentSummary>>>;
