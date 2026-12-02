using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class LearnerRepository(MaterialsWriteDbContext db) : ILearnerRepository
{
    public async Task<Learner> GetForUpdateAsync(UserId userId, CancellationToken ct)
        => await db.Learners.SingleOrDefaultAsync(l => l.UserId == userId, ct) ?? db.Learners.Add(Learner.For(userId)).Entity;
}
