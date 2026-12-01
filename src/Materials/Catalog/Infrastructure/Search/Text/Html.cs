namespace Materials.Catalog.Infrastructure.Search.Text;

/// <summary>Escapowanie tekstu do fragmentu z podświetleniem: <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>.</summary>
public static class Html
{
    public static string Escape(string text)
        => text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}
