namespace Materials.Application.Search;

public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, int? NextOffset);
