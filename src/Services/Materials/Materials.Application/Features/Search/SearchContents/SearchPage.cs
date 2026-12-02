namespace Materials.Application.Features.Search;

public sealed record SearchPage(IReadOnlyList<SearchItem> Items, string? NextCursor);
