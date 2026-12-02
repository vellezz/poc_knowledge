using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Reading.FindReferencingContents;

/// <summary>Opublikowane materiały wskazujące kod (<c>GET /v1/catalog/references</c>).</summary>
public sealed record FindReferencingContents(ReaderContext Reader, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;
