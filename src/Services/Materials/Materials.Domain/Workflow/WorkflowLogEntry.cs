using Materials.Domain.Common;

namespace Materials.Domain.Workflow;

public sealed class WorkflowLogEntry
{
    private WorkflowLogEntry()
    {
        UserId = string.Empty;
    }

    internal WorkflowLogEntry(VersionState? fromState, VersionState toState, string userId, string? comment, DateTimeOffset at)
    {
        FromState = fromState;
        ToState = toState;
        UserId = userId;
        Comment = comment;
        At = at;
    }

    public VersionState? FromState { get; private set; }

    public VersionState ToState { get; private set; }

    public string UserId { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string? Comment { get; private set; }
}
