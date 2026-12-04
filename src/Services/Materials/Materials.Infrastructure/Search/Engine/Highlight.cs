using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Search.Engine;

internal static class Highlight
{
    public const string PreTag = "";
    public const string PostTag = "";

    public static string Strip(string text) => text.Replace(PreTag, string.Empty, StringComparison.Ordinal).Replace(PostTag, string.Empty, StringComparison.Ordinal);

    public static bool HasMatch(string? formatted) => formatted is not null && formatted.Contains(PreTag, StringComparison.Ordinal);

    public static string ToHtml(string formatted)
        => Html.Escape(formatted).Replace(PreTag, "<em>", StringComparison.Ordinal).Replace(PostTag, "</em>", StringComparison.Ordinal);
}
