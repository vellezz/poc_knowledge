using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeLearnerRepository : ILearnerRepository
{
    public PendingList<Learner> Store { get; } = new();

    public List<Learner> Items => Store.Items;

    public Task<Learner?> FindAsync(UserId userId, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(l => l.UserId == userId));

    public Learner Add(Learner learner)
    {
        Store.Add(learner);
        return learner;
    }
}
