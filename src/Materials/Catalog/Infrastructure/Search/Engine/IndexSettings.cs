using Meilisearch;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Ustawienia indeksu języka. Kolejność <see cref="Searchable"/> to waga atrybutów (trafienie w tytule przed treścią).
/// Te same ustawienia dla każdego języka; pól lematów po prostu nie ma w dokumentach języków bez lematyzatora.
/// </summary>
internal static class IndexSettings
{
    public const string PrimaryKey = "contentId";

    /// <summary>Pola <c>*Folded</c> (bez diakrytyków) stoją za swoimi odpowiednikami: trafienie dokładne waży więcej.</summary>
    public static readonly IReadOnlyList<string> Searchable =
        ["title", "titleLemmas", "titleFolded", "summary", "tagNames", "bodyText", "bodyLemmas", "bodyFolded"];

    public static readonly IReadOnlyList<string> Filterable = ["experiences", "type", "tagCodes", "level", "ageBand"];

    /// <summary>Atrybuty przeszukiwane przez podpowiedzi.</summary>
    public static readonly IReadOnlyList<string> TitleAttributes = ["title", "titleLemmas", "titleFolded"];

    public static Settings Desired() => new()
    {
        SearchableAttributes = Searchable,
        FilterableAttributes = [.. Filterable.Select(a => new FilterableAttribute { Attribute = a })],
    };

    /// <summary>Czy ustawienia silnika odpowiadają oczekiwanym (przeszukiwane w tej samej kolejności, filtrowane jako zbiór).</summary>
    public static bool Match(Settings current)
        => (current.SearchableAttributes ?? []).SequenceEqual(Searchable, StringComparer.Ordinal)
           && (current.FilterableAttributes ?? []).Select(f => f.Attribute).ToHashSet(StringComparer.Ordinal)
               .SetEquals(Filterable);
}
