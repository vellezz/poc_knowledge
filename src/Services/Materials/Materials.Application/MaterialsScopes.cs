namespace Materials.Application;

/// <summary>
/// Zakresy (claim <c>scope</c>, wartości rozdzielone spacją) nadawane przez CIAM — jedyne źródło uprawnień serwisu.
/// Przypadki użycia wymagają ich przez <c>[RequiresScope]</c>; uprawnienia redakcyjne obiegu wynikają z zakresów
/// <c>materials.content.*</c> (<see cref="Editorial.CurrentEditor"/>).
/// </summary>
public static class MaterialsScopes
{
    /// <summary>Czytelnik: odczyty katalogu (<c>/v1/catalog/…</c>).</summary>
    public const string CatalogRead = "materials.catalog.read";

    /// <summary>Czytelnik: własna aktywność (<c>/v1/me/…</c>).</summary>
    public const string Activity = "materials.activity";

    /// <summary>Redakcja: odczyty panelu (<c>GET /v1/editorial/…</c>) i operacje obiegu (o samej operacji rozstrzyga agregat).</summary>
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

    /// <summary>Operacje: przebudowa indeksu wyszukiwania.</summary>
    public const string SearchReindex = "materials.search.reindex";
}
