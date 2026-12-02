using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>Tłumacz zdarzenia domenowego <typeparamref name="TEvent"/> na rekord kontraktu (zdarzenie integracyjne) do outboxa.</summary>
public abstract class IntegrationEventTranslator<TEvent> : IIntegrationEventTranslator
    where TEvent : IDomainEvent
{
    public Type EventType => typeof(TEvent);

    public object Translate(IDomainEvent domainEvent) => Translate((TEvent)domainEvent);

    protected abstract object Translate(TEvent domainEvent);
}
