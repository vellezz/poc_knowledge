using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

public interface IProcessedClientEventRepository
{
    Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct);

    Task<bool> ExistsAsync(UserId userId, Guid clientEventId, CancellationToken ct);

    void Add(ProcessedClientEvent marker);
}
