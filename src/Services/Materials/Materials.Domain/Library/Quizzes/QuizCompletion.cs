using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

/// <summary>
/// Zaliczony quiz użytkownika (D10, D19: identyfikator quizu to GUID), zasilany zdarzeniem <c>QuizCompleted</c> serwisu
/// testów — dostarczanym „co najmniej raz”. Jeden na użytkownika i quiz; zostaje najwcześniejszy czas zaliczenia.
/// </summary>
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

    /// <summary>Pierwsze zaliczenie quizu.</summary>
    public static QuizCompletion Record(UserId userId, Guid quizId, DateTimeOffset completedAt)
        => new(QuizCompletionId.New(), userId, quizId, completedAt);

    /// <summary>Kolejne dostarczenie tego samego zaliczenia: zostaje najwcześniejszy czas.</summary>
    public Result RecordAgain(DateTimeOffset completedAt)
    {
        if (CompletedAt <= completedAt) return Result.Success();
        CompletedAt = completedAt;
        return Result.Success();
    }
}
