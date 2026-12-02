using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeProcessedClientEventRepository : IProcessedClientEventRepository
{
    public PendingList<ProcessedClientEvent> Store { get; } = new();

    public List<ProcessedClientEvent> Items => Store.Items;

    public Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<Guid>>(Items.Where(p => p.UserId == userId && clientEventIds.Contains(p.ClientEventId)).Select(p => p.ClientEventId).ToHashSet());

    public Task<bool> ExistsAsync(UserId userId, Guid clientEventId, CancellationToken ct)
        => Task.FromResult(Items.Any(p => p.UserId == userId && p.ClientEventId == clientEventId));

    public void Add(ProcessedClientEvent marker) => Store.Add(marker);
}
