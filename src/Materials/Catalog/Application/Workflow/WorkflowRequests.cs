using Materials.Catalog.Application.Common;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Dziennik obiegu wersji (<c>GET /admin/versions/{id}/workflow-log</c>).</summary>
public sealed record GetWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;

/// <summary>Wersje do przeglądu (<c>GET /admin/review-due</c>).</summary>
public sealed record ListReviewDue(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;

/// <summary>Porównanie dwóch wersji (<c>GET /admin/versions/compare</c>).</summary>
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;

internal sealed class WorkflowRequestHandlers(WorkflowQueries queries)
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
