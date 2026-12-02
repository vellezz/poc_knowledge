namespace Materials.Domain.BuildingBlocks;

public sealed record Upserted<T>(T Value, bool Created);
