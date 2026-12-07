using Meilisearch;

namespace Materials.Infrastructure.Search.Engine;

internal static class IndexSettings
{
    public const string PrimaryKey = "id";

    public static readonly IReadOnlyList<string> Searchable =
        ["title", "titleLemmas", "titleFolded", "summary", "tagNames", "moduleTitles", "bodyText", "bodyLemmas", "bodyFolded"];

    public static readonly IReadOnlyList<string> Filterable = ["experiences", "kind", "type", "tagCodes", "level", "ageBand"];

    public static readonly IReadOnlyList<string> TitleAttributes = ["title", "titleLemmas", "titleFolded"];

    public static Settings Desired() => new()
    {
        SearchableAttributes = Searchable,
        FilterableAttributes = [.. Filterable.Select(a => new FilterableAttribute { Attribute = a })],
    };

    public static bool Match(Settings current)
        => (current.SearchableAttributes ?? []).SequenceEqual(Searchable, StringComparer.Ordinal)
           && (current.FilterableAttributes ?? []).Select(f => f.Attribute).ToHashSet(StringComparer.Ordinal)
               .SetEquals(Filterable);
}
