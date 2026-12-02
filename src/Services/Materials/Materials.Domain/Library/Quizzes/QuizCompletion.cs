using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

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

    public static QuizCompletion Record(UserId userId, Guid quizId, DateTimeOffset completedAt)
        => new(QuizCompletionId.New(), userId, quizId, completedAt);

    /// <summary>Czas zaliczenia po kolejnym dostarczeniu: najwcześniejszy z zapisanego i nowego.</summary>
    public static DateTimeOffset Earliest(DateTimeOffset stored, DateTimeOffset reported) => stored > reported ? reported : stored;
}
