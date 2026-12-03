using Materials.Application.Features.Library.Ports;
using Materials.Domain.Library.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Locking;

// Optimistic: nothing waits. Of two transactions that took the lock of one user, the later save fails on the row version
// (or, for the user's first write, on the unique index) and the command pipeline decides that command again on fresh data.
internal sealed class UserLock(MaterialsDbContext db, TimeProvider clock) : IUserLock
{
    public async Task TakeAsync(UserId userId, CancellationToken ct)
    {
        var learner = await db.Learners.SingleOrDefaultAsync(l => l.UserId == userId, ct);
        if (learner is null)
        {
            learner = new Learner(userId);
            db.Learners.Add(learner);
        }

        learner.Touch(clock.GetUtcNow());
    }
}
