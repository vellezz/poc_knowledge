namespace Materials.Domain.Markup;

public sealed record MarkupError(string Code, int Line, string Message);
