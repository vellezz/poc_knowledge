using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Contents;

/// <summary>Lista materiałów dla panelu (<c>GET /v1/editorial/contents</c>).</summary>
public sealed record ListContents(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentListItem>>>;
