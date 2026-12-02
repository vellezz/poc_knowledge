using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken ct);
}
