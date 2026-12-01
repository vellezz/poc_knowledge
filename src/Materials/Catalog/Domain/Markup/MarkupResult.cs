namespace Materials.Catalog.Domain.Markup;

public sealed record MarkupResult(
    bool IsValid,
    IReadOnlyList<MarkupError> Errors,
    string Markdown,
    string BodyJson,
    string BodyText,
    IReadOnlyList<MarkupReference> References,
    IReadOnlyList<string> MediaCodes,
    IReadOnlyList<ChecklistItemRef> ChecklistItems);

public sealed record MarkupReference(string Kind, string Code);

public sealed record ChecklistItemRef(string BlockId, string ItemId);
