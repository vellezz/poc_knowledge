namespace Materials.Application.Search;

/// <summary>Silnik nie zastosował zmiany w indeksie (zadanie zakończone błędem albo niezakończone w czasie).</summary>
public sealed class SearchIndexingException(string message, Exception? inner = null) : Exception(message, inner);
