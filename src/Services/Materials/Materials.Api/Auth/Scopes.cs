using Materials.Application;

namespace Materials.Api.Auth;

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

    public static IReadOnlyList<string> All { get; } =
        [CatalogRead, Activity, ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];

    public static IReadOnlyList<string> Editorial { get; } =
        [ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];
}
