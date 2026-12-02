using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct);
}
