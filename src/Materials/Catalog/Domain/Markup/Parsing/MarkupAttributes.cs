using Markdig.Syntax;

namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>Zawartość nawiasu klamrowego <c>{#id pole=wartość pole2="wartość ze spacją"}</c>.</summary>
internal sealed class MarkupAttributes
{
    public string? Id { get; set; }

    /// <summary>Pola w kolejności zapisu; powtórzenia zostają, żeby walidator mógł je zgłosić.</summary>
    public List<KeyValuePair<string, string>> Fields { get; } = [];

    /// <summary>Błędy zapisu samego nawiasu (np. niezamknięty cudzysłów): kod błędu + komunikat.</summary>
    public List<KeyValuePair<string, string>> Problems { get; } = [];
}

internal static class MarkupAttributesExtensions
{
    private static readonly object DataKey = typeof(MarkupAttributes);

    public static MarkupAttributes? GetMarkupAttributes(this IMarkdownObject node) =>
        node.GetData(DataKey) as MarkupAttributes;

    public static void SetMarkupAttributes(this IMarkdownObject node, MarkupAttributes attributes) =>
        node.SetData(DataKey, attributes);
}
