using Materials.Application.Common;
using Materials.Application.Editorial;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Infrastructure.Features.Workflow;

internal sealed class WorkflowQueryHandlers(WorkflowQueries queries)
    : IRequestHandler<GetWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>,
      IRequestHandler<ListReviewDue, Result<Page<ReviewDueItem>>>,
      IRequestHandler<CompareVersions, Result<VersionComparison>>
{
    public Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetWorkflowLog request, CancellationToken ct)
        => queries.LogAsync(request.VersionId, ct);

    public Task<Result<Page<ReviewDueItem>>> Handle(ListReviewDue request, CancellationToken ct)
        => queries.ReviewDueAsync(request.Before, request.Cursor, request.Limit, ct);

    public Task<Result<VersionComparison>> Handle(CompareVersions request, CancellationToken ct)
    {
        if (request.Left is not { } left || request.Right is not { } right)
        {
            return Task.FromResult<Result<VersionComparison>>(
                Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametry left i right (identyfikatory wersji) są wymagane."));
        }

        return queries.CompareAsync(left, right, ct);
    }
}
