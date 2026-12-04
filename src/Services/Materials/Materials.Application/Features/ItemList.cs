namespace Materials.Application.Features;

public sealed record ItemList<T>(IReadOnlyList<T> Items);
