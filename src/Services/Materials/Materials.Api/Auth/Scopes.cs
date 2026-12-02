using Materials.Application;

namespace Materials.Api.Auth;

/// <summary>
/// Polityki autoryzacji endpointów — po jednej na zakres <see cref="MaterialsScopes"/>, o nazwie zakresu
/// (<c>[Authorize(Policy = Scopes.X)]</c>); brak zakresu to 403 <c>forbidden</c>. Te same zakresy sprawdza potok
/// przypadków użycia (<c>[RequiresScope]</c>).
/// </summary>
public static class Scopes
{
    public const string CatalogRead = MaterialsScopes.CatalogRead;
    public const string Activity = MaterialsScopes.Activity;
    public const string ContentRead = MaterialsScopes.ContentRead;
    public const string ContentWrite = MaterialsScopes.ContentWrite;
    public const string ContentReview = MaterialsScopes.ContentReview;
    public const string ContentPublish = MaterialsScopes.ContentPublish;
    public const string ContentDelete = MaterialsScopes.ContentDelete;
    public const string DictionariesWrite = MaterialsScopes.DictionariesWrite;
    public const string SearchReindex = MaterialsScopes.SearchReindex;

    /// <summary>Wszystkie zakresy serwisu.</summary>
    public static IReadOnlyList<string> All { get; } =
        [CatalogRead, Activity, ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];

    /// <summary>Zakresy redakcji: każdy wymaga też identyfikatora użytkownika (<c>sub</c>) — działający użytkownik trafia do dziennika.</summary>
    public static IReadOnlyList<string> Editorial { get; } =
        [ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];
}
