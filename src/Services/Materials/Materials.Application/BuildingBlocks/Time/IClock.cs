namespace Materials.Application.BuildingBlocks.Time;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
