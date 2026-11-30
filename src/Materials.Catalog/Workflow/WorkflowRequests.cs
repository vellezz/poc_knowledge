using Materials.Catalog.Common;
using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Shared.Paging;
using Materials.Shared.Results;
using MediatR;

namespace Materials.Catalog.Workflow;

/// <summary>Przejście wersji (<c>POST /admin/versions/{id}/transitions</c>); <paramref name="To"/> to tekst stanu docelowego.</summary>
public sealed record TransitionVersion(Guid VersionId, string? To, string? Comment, string UserId, string Role) : IRequest<Result<TransitionResult>>;

/// <summary>Dziennik obiegu wersji (<c>GET /admin/versions/{id}/workflow-log</c>).</summary>
public sealed record GetWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;

/// <summary>Wersje do przeglądu (<c>GET /admin/review-due</c>).</summary>
public sealed record ListReviewDue(string? Before, string? Cursor, int? Limit) : IRequest<Result<Page<ReviewDueItem>>>;

/// <summary>Porównanie dwóch wersji (<c>GET /admin/versions/compare</c>).</summary>
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;

/// <summary>Miękkie usunięcie materiału (<c>DELETE /admin/contents/{id}</c>).</summary>
public sealed record DeleteContent(Guid ContentId, string UserId) : IRequest<Result<Done>>;

internal sealed class WorkflowRequestHandlers(WorkflowService workflow, WorkflowQueries queries, ContentDeletionService deletion)
    : IRequestHandler<TransitionVersion, Result<TransitionResult>>,
      IRequestHandler<GetWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>,
      IRequestHandler<ListReviewDue, Result<Page<ReviewDueItem>>>,
      IRequestHandler<CompareVersions, Result<VersionComparison>>,
      IRequestHandler<DeleteContent, Result<Done>>
{
    public Task<Result<TransitionResult>> Handle(TransitionVersion request, CancellationToken ct)
    {
        var to = TransitionTarget.Parse(request.To);
        return to.IsSuccess
            ? workflow.TransitionAsync(request.VersionId, to.Value, request.Comment, request.UserId, request.Role, ct)
            : Task.FromResult<Result<TransitionResult>>(to.Failure!);
    }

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

    public Task<Result<Done>> Handle(DeleteContent request, CancellationToken ct)
        => deletion.DeleteAsync(request.ContentId, request.UserId, ct);
}

/// <summary>Stan docelowy przejścia z żądania (tekst) — wspólny dla wersji materiałów i kursów.</summary>
internal static class TransitionTarget
{
    public static Result<VersionState> Parse(string? text)
        => EnumText.TryParse<VersionState>(text, out var to)
            ? to
            : Failure.Validation(ValidationError.ForField(
                "to", CatalogErrors.InvalidValue, "Stan docelowy to draft, in_review, approved, published albo withdrawn."));
}
