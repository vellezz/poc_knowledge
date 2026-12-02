namespace Materials.Application.Features.Search.SearchContents;

public sealed record SearchPage(IReadOnlyList<SearchItem> Items, string? NextCursor);
