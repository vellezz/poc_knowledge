using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>Tłumacz jednego typu zdarzenia domenowego (<see cref="EventType"/>) na rekord kontraktu.</summary>
public interface IIntegrationEventTranslator
{
    Type EventType { get; }

    object Translate(IDomainEvent domainEvent);
}
