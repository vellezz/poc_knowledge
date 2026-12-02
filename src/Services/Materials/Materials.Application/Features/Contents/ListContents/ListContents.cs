using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.ListContents;

/// <summary>Lista materiałów dla panelu (<c>GET /v1/editorial/contents</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListContents(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentListItem>>>;
