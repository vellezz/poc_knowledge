namespace Materials.Domain.Library.Quizzes;

/// <summary>Quizy zaliczone przez użytkownika z najwcześniejszym czasem zaliczenia każdego; liczą się tylko te, o które się pyta.</summary>
public sealed class PassedQuizzes
{
    private readonly Dictionary<Guid, DateTimeOffset> _passedAt;

    private PassedQuizzes(Dictionary<Guid, DateTimeOffset> passedAt) => _passedAt = passedAt;

    public static PassedQuizzes Of(IEnumerable<QuizCompletion> completions)
        => new(completions.GroupBy(c => c.QuizId).ToDictionary(g => g.Key, g => g.Min(c => c.CompletedAt)));

    /// <summary>Ile z <paramref name="quizIds"/> jest zaliczonych (quiz spoza listy się nie liczy).</summary>
    public int CountOf(IEnumerable<Guid> quizIds) => quizIds.Count(_passedAt.ContainsKey);

    /// <summary>Najpóźniejsze zaliczenie spośród <paramref name="quizIds"/> albo <c>null</c>, gdy żaden nie jest zaliczony.</summary>
    public DateTimeOffset? LastOf(IEnumerable<Guid> quizIds)
        => quizIds.Where(_passedAt.ContainsKey).Select(q => (DateTimeOffset?)_passedAt[q]).Max();
}
