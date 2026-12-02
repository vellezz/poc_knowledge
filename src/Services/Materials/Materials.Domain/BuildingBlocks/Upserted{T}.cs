namespace Materials.Domain.BuildingBlocks;

/// <summary>Wynik operacji „utwórz albo nadpisz”: wartość i to, czy powstał nowy rekord.</summary>
public sealed record Upserted<T>(T Value, bool Created);
