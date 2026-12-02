namespace Materials.Application.Search;

/// <summary>Silnik wyszukiwania nieosiągalny: odmowa połączenia, przekroczony czas żądania albo odpowiedź 5xx.</summary>
public sealed class SearchUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
