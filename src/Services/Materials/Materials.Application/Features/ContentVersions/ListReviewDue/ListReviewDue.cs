using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.ListReviewDue;

/// <summary>Wersje do przeglądu (<c>GET /v1/editorial/review-due</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListReviewDue(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;
