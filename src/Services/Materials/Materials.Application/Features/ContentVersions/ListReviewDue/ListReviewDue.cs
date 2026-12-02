using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.ContentVersions.ListReviewDue;

/// <summary>Wersje do przeglądu (<c>GET /v1/editorial/review-due</c>).</summary>
public sealed record ListReviewDue(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;
