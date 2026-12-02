namespace Materials.Application.ContextMap.Features.MyLibrary;

public sealed record MyContentPage(IReadOnlyList<MyContentItem> Items, string? NextCursor);
