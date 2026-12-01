namespace Materials.Catalog.Application.Search;

/// <summary>Silnik wyszukiwania nieosiągalny: odmowa połączenia, przekroczony czas żądania albo odpowiedź 5xx.</summary>
public sealed class SearchUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Silnik nie zastosował zmiany w indeksie (zadanie zakończone błędem albo niezakończone w czasie).</summary>
public sealed class SearchIndexingException(string message, Exception? inner = null) : Exception(message, inner);
