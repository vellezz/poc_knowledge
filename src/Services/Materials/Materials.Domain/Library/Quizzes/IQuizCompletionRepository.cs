using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

public interface IQuizCompletionRepository
{
    /// <summary>Zaliczenie quizu przez użytkownika albo <c>null</c>.</summary>
    Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct);

    void Add(QuizCompletion completion);

    /// <summary>
    /// Ile z podanych quizów użytkownik zaliczył — odczyt blokujący: zaliczenie zapisane, ale jeszcze niezatwierdzone przez
    /// równoległą transakcję jest czekane, a nie pomijane.
    /// </summary>
    Task<int> CountPassedAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct);
}
