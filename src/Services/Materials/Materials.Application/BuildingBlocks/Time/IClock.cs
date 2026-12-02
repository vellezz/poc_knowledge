namespace Materials.Application.BuildingBlocks.Time;

/// <summary>Zegar przypadków użycia; domena dostaje czas jako parametr i nigdy nie czyta zegara.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
