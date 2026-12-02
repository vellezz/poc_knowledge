using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

public interface IQuizCompletionRepository
{
    Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct);

    Task<IReadOnlyList<QuizCompletion>> PassedAmongAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct);

    void Add(QuizCompletion completion);
}
