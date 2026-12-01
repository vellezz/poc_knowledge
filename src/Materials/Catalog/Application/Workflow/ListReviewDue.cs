using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Wersje do przeglądu (<c>GET /admin/review-due</c>).</summary>
public sealed record ListReviewDue(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;
