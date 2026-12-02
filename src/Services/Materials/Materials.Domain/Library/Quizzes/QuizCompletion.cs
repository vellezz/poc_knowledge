using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

public sealed class QuizCompletion : AggregateRoot<QuizCompletionId>
{
    private QuizCompletion()
    {
    }

    private QuizCompletion(QuizCompletionId id, UserId userId, Guid quizId, DateTimeOffset completedAt)
        : base(id)
    {
        UserId = userId;
        QuizId = quizId;
        CompletedAt = completedAt;
    }

    public UserId UserId { get; private set; }

    public Guid QuizId { get; private set; }

    public DateTimeOffset CompletedAt { get; private set; }

    public static QuizCompletion Record(UserId userId, Guid quizId, DateTimeOffset completedAt)
        => new(QuizCompletionId.New(), userId, quizId, completedAt);

    public Result RecordAgain(DateTimeOffset completedAt)
    {
        if (CompletedAt <= completedAt) return Result.Success();
        CompletedAt = completedAt;
        return Result.Success();
    }
}
