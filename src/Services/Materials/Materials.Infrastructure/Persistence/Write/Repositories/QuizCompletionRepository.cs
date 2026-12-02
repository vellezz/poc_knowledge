using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class QuizCompletionRepository(MaterialsWriteDbContext db) : IQuizCompletionRepository
{
    public Task<QuizCompletion?> FindAsync(UserId userId, Guid quizId, CancellationToken ct)
        => db.QuizCompletions.SingleOrDefaultAsync(q => q.UserId == userId && q.QuizId == quizId, ct);

    public async Task<IReadOnlyList<QuizCompletion>> OfUserAsync(UserId userId, CancellationToken ct)
        => await db.QuizCompletions.AsNoTracking().Where(q => q.UserId == userId).ToListAsync(ct);

    public void Add(QuizCompletion completion) => db.QuizCompletions.Add(completion);
}
