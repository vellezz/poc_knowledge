using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

public interface IProcessedClientEventRepository
{
    Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct);

    Task<bool> ExistsAsync(UserId userId, Guid clientEventId, CancellationToken ct);

    /// <summary>Removes up to <paramref name="atMost"/> markers received before the given moment; answers how many went.</summary>
    Task<int> DeleteReceivedBeforeAsync(DateTimeOffset before, int atMost, CancellationToken ct);

    void Add(ProcessedClientEvent marker);
}
