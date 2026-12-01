using Materials.Catalog.Application.Search;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Filtr silnika: zawsze experience czytelnika, opcjonalnie typ, tag (kod), poziom i przedział wiekowy, łączone AND.
/// Każda wartość jest cytowanym literałem z escapowaniem (<c>\</c> i <c>"</c>); surowe wejście nigdy nie trafia do
/// składni filtra.
/// </summary>
internal static class SearchFilter
{
    public static string For(SearchQuery query)
    {
        var parts = new List<string> { Equal("experiences", query.Experience) };
        Add(parts, "type", query.Type);
        Add(parts, "tagCodes", query.Tag);
        Add(parts, "level", query.Level);
        Add(parts, "ageBand", query.AgeBand);
        return string.Join(" AND ", parts);
    }

    public static string Literal(string value)
        => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static void Add(List<string> parts, string attribute, string? value)
    {
        if (value is not null)
        {
            parts.Add(Equal(attribute, value));
        }
    }

    private static string Equal(string attribute, string value) => $"{attribute} = {Literal(value)}";
}
