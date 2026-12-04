namespace Materials.Contracts;

public sealed record QuizCompleted(
    Guid EventId,
    DateTimeOffset CompletedAt,
    string UserId,
    Guid QuizId,
    Guid? AttemptId = null,
    decimal? Score = null,
    string? Language = null);
