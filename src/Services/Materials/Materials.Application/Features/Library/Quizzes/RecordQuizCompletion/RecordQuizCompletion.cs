using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record RecordQuizCompletion(string UserId, Guid QuizId, DateTimeOffset CompletedAt, Guid EventId) : ICommand, IRerunnableCommand;
