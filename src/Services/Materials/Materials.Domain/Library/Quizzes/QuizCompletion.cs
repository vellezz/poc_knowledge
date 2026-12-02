using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes.Events;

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

    /// <summary>Pierwsze zaliczenie quizu: <see cref="QuizPassed"/> (po nim sprawdza się ukończenie materiałów, które go wymagają).</summary>
    public static QuizCompletion Record(UserId userId, Guid quizId, DateTimeOffset completedAt)
    {
        var completion = new QuizCompletion(QuizCompletionId.New(), userId, quizId, completedAt);
        completion.Raise(new QuizPassed(userId, quizId, completedAt));
        return completion;
    }

    /// <summary>Kolejne dostarczenie tego samego zaliczenia: zostaje najwcześniejszy czas, bez zdarzenia.</summary>
    public Result RecordAgain(DateTimeOffset completedAt)
    {
        if (CompletedAt <= completedAt) return Result.Success();
        CompletedAt = completedAt;
        return Result.Success();
    }
}
