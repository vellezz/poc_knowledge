namespace Materials.Catalog.Application.Search;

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

/// <summary>
/// Operacje utrzymaniowe na indeksie języka (nieniszcząca przebudowa po utracie indeksu lub zmianie nazw tagów).
/// Każda operacja omija pamięć ustawień i sama sprawdza indeks; błąd silnika to wyjątek.
/// </summary>
public interface ISearchIndexMaintenance
{
    /// <summary>Zakłada indeks języka, jeśli go nie ma, i poprawia jego ustawienia, jeśli są inne niż oczekiwane.</summary>
    Task EnsureIndexAsync(string language, CancellationToken ct);

    /// <summary>Wstawia albo podmienia partię dokumentów jednego języka jednym zadaniem silnika.</summary>
    Task IndexBatchAsync(string language, IReadOnlyList<SearchDocument> documents, CancellationToken ct);

    /// <summary>Usuwa dokumenty materiałów z indeksu języka jednym zadaniem silnika.</summary>
    Task RemoveBatchAsync(string language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);

    /// <summary>Identyfikatory materiałów, których dokumenty są teraz w indeksie języka (stronicowanie po stronie silnika).</summary>
    Task<IReadOnlyList<Guid>> ListDocumentIdsAsync(string language, CancellationToken ct);
}
