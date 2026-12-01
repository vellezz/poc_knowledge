using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Opublikowane materiały wskazujące kod (<c>GET /v1/catalog/references</c>).</summary>
public sealed record FindReferencingContents(ReaderContext Reader, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;
