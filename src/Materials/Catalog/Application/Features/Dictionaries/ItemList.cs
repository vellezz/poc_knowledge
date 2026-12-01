namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Lista słownika bez stronicowania (słowniki experience i języków są krótkie).</summary>
public sealed record ItemList<T>(IReadOnlyList<T> Items);
