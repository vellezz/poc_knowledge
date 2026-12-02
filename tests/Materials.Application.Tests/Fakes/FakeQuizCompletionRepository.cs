using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeQuizCompletionRepository : IQuizCompletionRepository
{
    public PendingList<QuizCompletion> Store { get; } = new();

    public List<QuizCompletion> Items => Store.Items;

    public Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(q => q.UserId == userId && q.QuizId == quizId));

    public Task<IReadOnlyList<QuizCompletion>> OfUserAsync(UserId userId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<QuizCompletion>>([.. Items.Where(q => q.UserId == userId)]);

    public void Add(QuizCompletion completion) => Store.Add(completion);
}
