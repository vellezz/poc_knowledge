using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

public sealed class Learner : AggregateRoot<LearnerId>
{
    private Learner()
    {
    }

    private Learner(LearnerId id, UserId userId)
        : base(id) => UserId = userId;

    public UserId UserId { get; private set; }

    public DateTimeOffset LastTouchedAt { get; private set; }

    public int TouchCount { get; private set; }

    public static Learner For(UserId userId) => new(LearnerId.New(), userId);

    public void Touch(DateTimeOffset now)
    {
        TouchCount++;
        LastTouchedAt = now;
    }
}
