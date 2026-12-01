namespace Materials.Catalog.Application.Search;

public sealed record SearchPage(IReadOnlyList<SearchItem> Items, string? NextCursor);
