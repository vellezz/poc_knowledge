namespace Materials.Application.Features;

public sealed record Upserted<T>(T Value, bool Created);
