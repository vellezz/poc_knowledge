namespace Materials.Infrastructure.Search;

public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, int? NextOffset);
