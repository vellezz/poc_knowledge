namespace Materials.Catalog.Application.Features.Search;

public sealed record SearchPage(IReadOnlyList<SearchItem> Items, string? NextCursor);
