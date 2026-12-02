namespace Materials.Application.Search;

/// <summary>Strona trafień; <see cref="NextOffset"/> jest pusty, gdy dalej nic nie ma.</summary>
public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, int? NextOffset);
