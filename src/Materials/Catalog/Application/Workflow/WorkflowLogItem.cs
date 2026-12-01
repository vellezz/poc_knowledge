namespace Materials.Catalog.Application.Workflow;

public sealed record WorkflowLogItem(string? FromState, string ToState, string UserId, DateTimeOffset At, string? Comment);
