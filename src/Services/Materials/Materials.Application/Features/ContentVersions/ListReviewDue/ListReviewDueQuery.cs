using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.ListReviewDue;

public sealed record ListReviewDueQuery(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;
