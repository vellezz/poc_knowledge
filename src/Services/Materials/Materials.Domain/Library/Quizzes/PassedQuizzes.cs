namespace Materials.Domain.Library.Quizzes;

public sealed class PassedQuizzes
{
    private readonly Dictionary<Guid, DateTimeOffset> _passedAt;

    private PassedQuizzes(Dictionary<Guid, DateTimeOffset> passedAt) => _passedAt = passedAt;

    public static PassedQuizzes Of(IEnumerable<QuizCompletion> completions)
        => new(completions.GroupBy(c => c.QuizId).ToDictionary(g => g.Key, g => g.Min(c => c.CompletedAt)));

    public int CountOf(IEnumerable<Guid> quizIds) => quizIds.Count(_passedAt.ContainsKey);

    public DateTimeOffset? LastOf(IEnumerable<Guid> quizIds)
        => quizIds.Where(_passedAt.ContainsKey).Select(q => (DateTimeOffset?)_passedAt[q]).Max();
}
