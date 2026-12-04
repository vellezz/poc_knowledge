namespace Materials.Infrastructure.Search;

public sealed class SearchUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
