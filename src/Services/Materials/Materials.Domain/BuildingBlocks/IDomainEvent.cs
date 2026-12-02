namespace Materials.Domain.BuildingBlocks;

/// <summary>Fakt, który zaszedł w agregacie (czas przeszły). Jednostka pracy zbiera je przy zapisie.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
