namespace Materials.Domain.Markup;

public sealed record MarkupResult(
    bool IsValid,
    IReadOnlyList<MarkupError> Errors,
    string Markdown,
    string BodyJson,
    string BodyText,
    IReadOnlyList<MarkupReference> References,
    IReadOnlyList<string> MediaCodes,
    IReadOnlyList<ChecklistItemRef> ChecklistItems);
