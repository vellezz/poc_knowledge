using Materials.Domain.Codes;

namespace Materials.Application.Search;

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
    Task RemoveAsync(Guid contentId, LanguageCode language, CancellationToken ct);
}
