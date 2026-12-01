namespace Materials.Catalog.Domain.Markup;

/// <summary>Błąd składni treści. <paramref name="Line"/> liczona od 1: linia, w której zaczyna się błędny element.</summary>
public sealed record MarkupError(string Code, int Line, string Message);
