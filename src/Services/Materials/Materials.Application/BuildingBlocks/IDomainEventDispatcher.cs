using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>Przekazuje zdarzenie domenowe wszystkim jego <see cref="IDomainEventHandler{TEvent}"/> z bieżącego zakresu.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken ct);
}
