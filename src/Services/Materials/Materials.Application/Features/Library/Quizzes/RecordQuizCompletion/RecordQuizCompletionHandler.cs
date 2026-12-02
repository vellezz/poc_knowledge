using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Completion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;

internal sealed class RecordQuizCompletionHandler(
    IQuizCompletionRepository quizzes, ILearnerRepository learners, ContentCompletionByQuiz contents, IClock clock)
    : ICommandHandler<RecordQuizCompletion>
{
    public async Task<Result> Handle(RecordQuizCompletion command, CancellationToken cancellationToken)
    {
        if (!UserId.IsWellFormed(command.UserId)) return QuizCompletionErrors.InvalidMessage;
        if (command.QuizId == Guid.Empty || command.EventId == Guid.Empty) return QuizCompletionErrors.InvalidMessage;
        if (command.CompletedAt == default) return QuizCompletionErrors.InvalidMessage;
        var userId = UserId.From(command.UserId);
        var completedAt = ClientTime.Clamp(command.CompletedAt, clock.UtcNow);
        var completion = await quizzes.FindAsync(userId, command.QuizId, cancellationToken);
        if (completion is not null) return completion.RecordAgain(completedAt);
        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.UtcNow);
        completion = QuizCompletion.Record(userId, command.QuizId, completedAt);
        quizzes.Add(completion);
        await contents.NoteQuizPassedAsync(completion, cancellationToken);
        return Result.Success();
    }
}
