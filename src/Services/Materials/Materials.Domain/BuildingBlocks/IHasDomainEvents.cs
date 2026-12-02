namespace Materials.Domain.BuildingBlocks;

/// <summary>Źródło zdarzeń domenowych (agregat): zdarzenia podniesione od ostatniego zapisu.</summary>
public interface IHasDomainEvents
{
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
