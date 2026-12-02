using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

public interface IQuizCompletionRepository
{
    /// <summary>Zaliczenie quizu przez użytkownika albo <c>null</c>.</summary>
    Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct);

    /// <summary>Zaliczenia użytkownika spośród <paramref name="quizIds"/> (odczyt faktów; pusta lista bez zapytania).</summary>
    Task<IReadOnlyList<QuizCompletion>> PassedAmongAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct);

    void Add(QuizCompletion completion);
}
