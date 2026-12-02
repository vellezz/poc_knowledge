namespace Materials.Application.Features.Library.MyLibrary;

public sealed record MyContentPage(IReadOnlyList<MyContentItem> Items, string? NextCursor);
