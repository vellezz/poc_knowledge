namespace Materials.Domain.BuildingBlocks;

public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
