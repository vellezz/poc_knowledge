using Materials.Catalog.Infrastructure.Search.Text;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Podświetlenie z silnika bez ryzyka wstrzyknięcia HTML: silnik otacza trafienia znakami z obszaru prywatnego Unicode
/// (usuniętymi z indeksowanego tekstu), a dopiero po escapowaniu tekstu zamieniamy je na <c>&lt;em&gt;</c>/<c>&lt;/em&gt;</c>.
/// </summary>
internal static class Highlight
{
    public const string PreTag = "";
    public const string PostTag = "";

    public static string Strip(string text) => text.Replace(PreTag, string.Empty, StringComparison.Ordinal).Replace(PostTag, string.Empty, StringComparison.Ordinal);

    public static bool HasMatch(string? formatted) => formatted is not null && formatted.Contains(PreTag, StringComparison.Ordinal);

    public static string ToHtml(string formatted)
        => Html.Escape(formatted).Replace(PreTag, "<em>", StringComparison.Ordinal).Replace(PostTag, "</em>", StringComparison.Ordinal);
}
