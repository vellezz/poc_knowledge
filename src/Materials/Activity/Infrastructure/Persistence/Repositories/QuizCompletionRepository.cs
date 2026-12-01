using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Quizzes;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Infrastructure.Persistence.Repositories;

internal sealed class QuizCompletionRepository(ActivityWriteDbContext db) : IQuizCompletionRepository
{
    public async Task RecordAsync(QuizCompletion completion, CancellationToken ct)
    {
        var userId = completion.UserId;
        var quizId = completion.QuizId;
        var at = completion.CompletedAt;

        // QuizCompletion.Earliest w jednym poleceniu: zostaje wcześniejszy z zapisanego i nowego czasu.
        var updated = await db.QuizCompletions
            .Where(q => q.UserId == userId && q.QuizId == quizId)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.CompletedAt, q => q.CompletedAt > at ? at : q.CompletedAt), ct);
        if (updated == 0)
            db.QuizCompletions.Add(completion);
    }

    public Task<int> CountPassedAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct)
    {
        var ids = quizIds.ToList();

        // Zaliczone quizy czytane blokująco (READCOMMITTEDLOCK): zaliczenie zatwierdzane równolegle jest czekane, nie
        // pomijane w starszej wersji — gwarancja nie zależy od opcji READ_COMMITTED_SNAPSHOT bazy.
        return db.QuizCompletions
            .FromSql($"SELECT * FROM [activity].[uqcom_user_quiz_completion] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [uqcom_user_id] = {userId.Value}")
            .CountAsync(q => ids.Contains(q.QuizId), ct);
    }
}
