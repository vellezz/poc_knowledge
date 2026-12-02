namespace Materials.Application;

public static class MaterialsScopes
{
    public const string CatalogRead = "materials.catalog.read";

    public const string Activity = "materials.activity";

    public const string ContentRead = "materials.content.read";

    public const string ContentWrite = "materials.content.write";

    public const string ContentReview = "materials.content.review";

    public const string ContentPublish = "materials.content.publish";

    public const string ContentDelete = "materials.content.delete";

    public const string DictionariesWrite = "materials.dictionaries.write";

    public const string SearchReindex = "materials.search.reindex";

    public static IReadOnlyList<string> All { get; } =
        [CatalogRead, Activity, ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];

    public static IReadOnlyList<string> Editorial { get; } =
        [ContentRead, ContentWrite, ContentReview, ContentPublish, ContentDelete, DictionariesWrite, SearchReindex];
}
