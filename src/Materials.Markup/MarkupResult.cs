namespace Materials.Markup;

public sealed record MarkupResult(bool IsValid, IReadOnlyList<MarkupError> Errors);
