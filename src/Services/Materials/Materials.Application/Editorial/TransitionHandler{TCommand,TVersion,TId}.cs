using System.Diagnostics;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Editorial;

// The workflow is the same for every kind of version. Publishing and withdrawing also involve the subject of the version
// (a content or a course), so those two steps are supplied per kind.
internal abstract class TransitionHandler<TCommand, TVersion, TId>(ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<TCommand, Result<WrittenVersion>>
    where TCommand : TransitionCommand
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
{
    public async Task<Result<WrittenVersion>> Handle(TCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        if (!EnumText.TryParse<WorkflowAction>(command.Action, out var action)) return EditorialVersionErrors.UnknownAction;
        var version = await FindVersionAsync(TId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var now = clock.GetUtcNow();
        var transitioned = action switch
        {
            WorkflowAction.Submit => version.SubmitForReview(editor, command.Comment, now),
            WorkflowAction.Approve => version.Approve(editor, command.Comment, now),
            WorkflowAction.Reject => version.Reject(editor, command.Comment, now),
            WorkflowAction.Recall => version.RecallFromReview(editor, command.Comment, now),
            WorkflowAction.SendBack => version.SendBackToDraft(editor, command.Comment, now),
            WorkflowAction.Comment => version.Comment(editor, command.Comment, now),
            WorkflowAction.Schedule => version.SchedulePublication(editor, command.PublishAt, now),
            WorkflowAction.Unschedule => version.CancelPublication(editor),
            WorkflowAction.Publish => await PublishAsync(version, editor, command.Comment, now, cancellationToken),
            WorkflowAction.Withdraw => await WithdrawAsync(version, editor, command.Comment, now, cancellationToken),
            _ => throw new UnreachableException($"Akcja {action} nie ma przejścia."),
        };
        if (transitioned.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }

    protected abstract Task<TVersion?> FindVersionAsync(TId versionId, CancellationToken ct);

    protected abstract Task<Result> PublishAsync(TVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct);

    protected abstract Task<Result> WithdrawAsync(TVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct);
}
