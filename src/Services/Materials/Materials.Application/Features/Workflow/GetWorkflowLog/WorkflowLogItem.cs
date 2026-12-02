namespace Materials.Application.Features.Workflow;

public sealed record WorkflowLogItem(string? FromState, string ToState, string UserId, DateTimeOffset At, string? Comment);
