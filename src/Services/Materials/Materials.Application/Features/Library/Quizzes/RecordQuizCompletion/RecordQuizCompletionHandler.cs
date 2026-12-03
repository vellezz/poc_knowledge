using Materials.Application.Features.Library.Completion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Quizzes;
using MediatR;

namespace Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;

internal sealed class RecordQuizCompletionHandler(
    IQuizCompletionRepository quizzes, ILearnerRepository learners, ContentCompletionByQuiz contents, TimeProvider clock)
    : IRequestHandler<RecordQuizCompletionCommand, Result>
{
    private static readonly Failure InvalidMessage = Failure.BadRequest(
        "invalid_message", "Zaliczenie quizu wymaga eventId, userId (do 64 znaków), quizId i completedAt.");

    public async Task<Result> Handle(RecordQuizCompletionCommand command, CancellationToken cancellationToken)
    {
        if (!UserId.Create(command.UserId).TryGetValue(out var userId, out _)) return InvalidMessage;
        if (command.QuizId == Guid.Empty || command.EventId == Guid.Empty) return InvalidMessage;
        if (command.CompletedAt == default) return InvalidMessage;
        var completedAt = ClientTime.Clamp(command.CompletedAt, clock.GetUtcNow());
        var completion = await quizzes.FindAsync(userId, command.QuizId, cancellationToken);
        if (completion is not null)
        {
            completion.RecordAgain(completedAt);
            return Result.Success();
        }

        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.GetUtcNow());
        completion = QuizCompletion.Record(userId, command.QuizId, completedAt);
        quizzes.Add(completion);
        await contents.NoteQuizPassedAsync(completion, cancellationToken);
        return Result.Success();
    }
}
