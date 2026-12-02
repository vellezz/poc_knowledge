using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class QuizCompletionRepository(MaterialsWriteDbContext db) : IQuizCompletionRepository
{
    public Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct)
        => db.QuizCompletions.SingleOrDefaultAsync(q => q.UserId == userId && q.QuizId == quizId, ct);

    public void Add(QuizCompletion completion) => db.QuizCompletions.Add(completion);

    public async Task<int> CountPassedAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct)
    {
        if (quizIds.Count == 0)
            return 0;

        // READCOMMITTEDLOCK: zaliczenie zapisane, ale niezatwierdzone przez równoległą transakcję jest czekane, a nie pomijane
        // w starszej wersji — niezależnie od opcji READ_COMMITTED_SNAPSHOT bazy. FORCESEEK po indeksie (użytkownik, quiz):
        // skan małej tabeli czekałby na wiersze innych użytkowników (zakleszczenia między użytkownikami).
        var ids = quizIds.ToList();
        return await db.QuizCompletions
            .FromSql($"SELECT * FROM [materials].[uqcom_user_quiz_completion] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [uqcom_user_id] = {userId.Value}")
            .AsNoTracking()
            .CountAsync(q => ids.Contains(q.QuizId), ct);
    }
}
