using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes;

public interface IQuizCompletionRepository
{
    /// <summary>Zaliczenie quizu przez użytkownika albo <c>null</c>.</summary>
    Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct);

    /// <summary>Wszystkie zaliczenia użytkownika (odczyt dla warunku ukończenia materiału).</summary>
    Task<IReadOnlyList<QuizCompletion>> OfUserAsync(UserId userId, CancellationToken ct);

    void Add(QuizCompletion completion);
}
