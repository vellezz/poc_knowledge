namespace Materials.Search;

/// <summary>
/// Wyszukiwanie ukryte za własnym interfejsem (specyfikacja: „szukaj, zaindeksuj wersję, usuń z indeksu”). Indeks jest
/// jeden na język. Zmiany w indeksie kończą się dopiero, gdy silnik je zastosował; porażka lub przekroczenie czasu to
/// wyjątek (wywołujący, np. outbox, ponawia). Niedostępny silnik to <see cref="SearchUnavailableException"/>.
/// </summary>
public interface ISearchIndex
{
    Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct);

    /// <summary>Wstawia albo podmienia dokument materiału w indeksie jego języka.</summary>
    Task IndexAsync(SearchDocument document, CancellationToken ct);

    /// <summary>Usuwa dokument materiału z indeksu języka; brak dokumentu lub indeksu nie jest błędem.</summary>
    Task RemoveAsync(Guid contentId, string language, CancellationToken ct);
}

/// <summary>Operacje utrzymaniowe na całym indeksie języka (przebudowa po utracie indeksu lub zmianie nazw tagów).</summary>
public interface ISearchIndexMaintenance
{
    /// <summary>Usuwa wszystkie dokumenty z indeksu języka (indeks i jego ustawienia zostają).</summary>
    Task ClearAsync(string language, CancellationToken ct);

    /// <summary>Wstawia albo podmienia partię dokumentów jednego języka jednym zadaniem silnika.</summary>
    Task IndexBatchAsync(string language, IReadOnlyList<SearchDocument> documents, CancellationToken ct);
}
