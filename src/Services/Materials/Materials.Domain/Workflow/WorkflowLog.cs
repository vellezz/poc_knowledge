using Materials.Domain.Common;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Workflow;

/// <summary>
/// Wpis dziennika obiegu: jedna zmiana stanu wersji materiału albo kursu (<see cref="VersionStateChanged"/>). Wpis tylko
/// przybywa — nie zmienia się i nie znika; wersję wskazuje kolumnami własnymi, bez klucza obcego.
/// </summary>
public sealed class WorkflowLog
{
    private WorkflowLog()
    {
        UserId = string.Empty;
    }

    private WorkflowLog(VersionStateChanged change)
    {
        Id = Guid.CreateVersion7();
        VersionId = change.VersionId;
        SubjectKind = change.Subject;
        FromState = change.From;
        ToState = change.To;
        UserId = change.UserId;
        At = change.OccurredAt;
        Comment = change.Comment;
    }

    public Guid Id { get; private set; }

    public Guid VersionId { get; private set; }

    public SubjectKind SubjectKind { get; private set; }

    public VersionState? FromState { get; private set; }

    public VersionState ToState { get; private set; }

    public string UserId { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string? Comment { get; private set; }

    /// <summary>Wpis zmiany stanu wersji.</summary>
    public static WorkflowLog Of(VersionStateChanged change) => new(change);
}
