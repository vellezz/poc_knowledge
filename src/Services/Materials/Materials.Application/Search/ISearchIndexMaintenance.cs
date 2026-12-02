using Materials.Domain.Codes;

namespace Materials.Application.Search;

/// <summary>
/// Operacje utrzymaniowe na indeksie języka (nieniszcząca przebudowa po utracie indeksu lub zmianie nazw tagów).
/// Każda operacja omija pamięć ustawień i sama sprawdza indeks; błąd silnika to wyjątek.
/// </summary>
public interface ISearchIndexMaintenance
{
    /// <summary>Zakłada indeks języka, jeśli go nie ma, i poprawia jego ustawienia, jeśli są inne niż oczekiwane.</summary>
    Task EnsureIndexAsync(LanguageCode language, CancellationToken ct);

    /// <summary>Wstawia albo podmienia partię dokumentów jednego języka jednym zadaniem silnika.</summary>
    Task IndexBatchAsync(LanguageCode language, IReadOnlyList<SearchDocument> documents, CancellationToken ct);

    /// <summary>Usuwa dokumenty materiałów z indeksu języka jednym zadaniem silnika.</summary>
    Task RemoveBatchAsync(LanguageCode language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);

    /// <summary>Identyfikatory materiałów, których dokumenty są teraz w indeksie języka (stronicowanie po stronie silnika).</summary>
    Task<IReadOnlyList<Guid>> ListDocumentIdsAsync(LanguageCode language, CancellationToken ct);
}
