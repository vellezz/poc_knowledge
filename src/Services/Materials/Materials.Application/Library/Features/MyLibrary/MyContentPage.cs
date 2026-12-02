namespace Materials.Application.Library.Features.MyLibrary;

public sealed record MyContentPage(IReadOnlyList<MyContentItem> Items, string? NextCursor);
