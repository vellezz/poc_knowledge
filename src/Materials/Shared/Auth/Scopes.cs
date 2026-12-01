namespace Materials.Shared.Auth;

/// <summary>
/// Zakresy (claim <c>scope</c>, wartości rozdzielone spacją) nadawane przez CIAM — jedyne źródło uprawnień serwisu.
/// Każdy zakres ma politykę autoryzacji o tej samej nazwie (<c>[Authorize(Policy = Scopes.X)]</c>); brak zakresu to
/// 403 <c>forbidden</c>.
/// </summary>
public static class Scopes
{
    /// <summary>Czytelnik: odczyty katalogu (<c>/v1/catalog/…</c>).</summary>
    public const string CatalogRead = "materials.catalog.read";

    /// <summary>Czytelnik: własna aktywność (<c>/v1/me/…</c>).</summary>
    public const string Activity = "materials.activity";

    /// <summary>Redakcja: odczyty panelu (<c>GET /v1/editorial/…</c>) i przejścia obiegu (o samym przejściu rozstrzyga domena).</summary>
    public const string ContentRead = "materials.content.read";

    /// <summary>Redakcja: tworzenie materiałów i kursów, nowe wersje, zapis szkicu, wysłanie do recenzji.</summary>
    public const string ContentWrite = "materials.content.write";

    /// <summary>Redakcja: zatwierdzenie i odrzucenie wersji w recenzji.</summary>
    public const string ContentReview = "materials.content.review";

    /// <summary>Redakcja: publikacja, cofnięcie zatwierdzonej do szkicu, wycofanie opublikowanej.</summary>
    public const string ContentPublish = "materials.content.publish";

    /// <summary>Redakcja: usunięcie materiału albo kursu.</summary>
    public const string ContentDelete = "materials.content.delete";

    /// <summary>Redakcja: zmiany słowników (tagi, osoby, pojęcia, experience, języki).</summary>
    public const string DictionariesWrite = "materials.dictionaries.write";

    /// <summary>Operacje: przebudowa indeksu wyszukiwania (decyzja R4b, do potwierdzenia w CIAM; z dawnych ról ma go tylko operator).</summary>
    public const string SearchReindex = "materials.search.reindex";

    /// <summary>Wszystkie zakresy serwisu.</summary>
    public static IReadOnlyList<string> All { get; } =
        [CatalogRead, Activity, ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];

    /// <summary>Zakresy redakcji: każdy wymaga też identyfikatora użytkownika (<c>sub</c>) — działający użytkownik trafia do dziennika.</summary>
    public static IReadOnlyList<string> Editorial { get; } =
        [ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];
}
