using Materials.Domain.Library.Common;

namespace Materials.Infrastructure.Persistence.Locking;

// One row per user with no data of its own. Every write to it changes the row version, which is what UserLock relies on.
internal sealed class Learner
{
    private Learner()
    {
    }

    public Learner(UserId userId)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
    }

    public Guid Id { get; private set; }

    public UserId UserId { get; private set; }

    public DateTimeOffset LastTouchedAt { get; private set; }

    public int TouchCount { get; private set; }

    public void Touch(DateTimeOffset now)
    {
        TouchCount++;
        LastTouchedAt = now;
    }
}
