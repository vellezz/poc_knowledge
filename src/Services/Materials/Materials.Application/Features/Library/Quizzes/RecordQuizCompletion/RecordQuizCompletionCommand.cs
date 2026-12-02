using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;

public sealed record RecordQuizCompletionCommand(string UserId, Guid QuizId, DateTimeOffset CompletedAt, Guid EventId) : ICommand;
