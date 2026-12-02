namespace Materials.Domain.Library.Progress;

public sealed record CompletedContent(Guid ContentId, DateTimeOffset CompletedAt);
