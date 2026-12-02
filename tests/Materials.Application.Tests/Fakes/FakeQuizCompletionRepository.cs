using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeQuizCompletionRepository : IQuizCompletionRepository
{
    public PendingList<QuizCompletion> Store { get; } = new();

    public List<QuizCompletion> Items => Store.Items;

    public Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(q => q.UserId == userId && q.QuizId == quizId));

    public void Add(QuizCompletion completion) => Store.Add(completion);

    public Task<int> CountPassedAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct)
        => Task.FromResult(Items.Count(q => q.UserId == userId && quizIds.Contains(q.QuizId)));
}
