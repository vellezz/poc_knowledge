namespace Materials.Infrastructure.Search;

public sealed class SearchIndexingException(string message, Exception? inner = null) : Exception(message, inner);
