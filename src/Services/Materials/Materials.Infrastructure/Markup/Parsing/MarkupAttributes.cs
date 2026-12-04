using Markdig.Syntax;

namespace Materials.Infrastructure.Markup.Parsing;

internal sealed class MarkupAttributes
{
    public string? Id { get; set; }

    public List<KeyValuePair<string, string>> Fields { get; } = [];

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
