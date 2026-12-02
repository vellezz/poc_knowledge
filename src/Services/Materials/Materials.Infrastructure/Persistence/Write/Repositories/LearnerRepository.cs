using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class LearnerRepository(MaterialsWriteDbContext db) : ILearnerRepository
{
    public Task<Learner?> FindAsync(UserId userId, CancellationToken ct) => db.Learners.SingleOrDefaultAsync(l => l.UserId == userId, ct);

    public Learner Add(Learner learner) => db.Learners.Add(learner).Entity;
}
