using Materials.Infrastructure.Search;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Search.Engine;

internal static class SearchFilter
{
    public static string For(SearchCriteria query)
    {
        var parts = new List<string> { Equal("experiences", query.Experience.Value) };
        Add(parts, "kind", query.Kind is { } kind ? EnumText.ToText(kind) : null);
        Add(parts, "type", query.Type is { } type ? EnumText.ToText(type) : null);
        Add(parts, "tagCodes", query.Tag?.Value);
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
