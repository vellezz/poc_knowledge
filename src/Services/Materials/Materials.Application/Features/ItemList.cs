namespace Materials.Application.Features;

/// <summary>Lista słownika bez stronicowania (słowniki experience i języków są krótkie).</summary>
public sealed record ItemList<T>(IReadOnlyList<T> Items);
