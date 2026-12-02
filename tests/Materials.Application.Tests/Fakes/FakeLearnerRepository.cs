using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeLearnerRepository : ILearnerRepository
{
    public PendingList<Learner> Store { get; } = new();

    public List<Learner> Items => Store.Items;

    public Task<Learner> GetForUpdateAsync(UserId userId, CancellationToken ct)
    {
        if (Items.SingleOrDefault(l => l.UserId == userId) is { } learner)
            return Task.FromResult(learner);
        var added = Learner.For(userId);
        Store.Add(added);
        return Task.FromResult(added);
    }
}
