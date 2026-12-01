using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace Materials.Catalog.Domain.Markup.Model;

/// <summary>
/// Tekst w drzewie Markdig → lista <see cref="Span"/>. Sąsiednie fragmenty o tym samym formatowaniu są łączone;
/// twarde łamanie linii to <c>\n</c>, miękkie — spacja; obrazy (krok w <c>:::steps</c>) i pole <c>[ ]</c> są pomijane.
/// </summary>
internal static class SpanBuilder
{
    private static readonly string[] CodeSchemes = ["content", "cite", "term"];

    public static IReadOnlyList<Span> Build(ContainerInline? inlines)
    {
        var spans = new List<Span>();
        Append(inlines, new Span(""), spans);
        return Trim(spans);
    }

    /// <summary>Zwykły tekst (nagłówek, tekst alternatywny obrazu).</summary>
    public static string PlainText(ContainerInline? inlines) => string.Concat(Build(inlines).Select(span => span.Text));

    public static SpanLink LinkOf(string url)
    {
        var colon = url.IndexOf(':');
        var scheme = colon < 0 ? "" : url[..colon];
        return CodeSchemes.Contains(scheme, StringComparer.Ordinal)
            ? new SpanLink(scheme, url[(colon + 1)..])
            : new SpanLink(SpanLink.Url, url);
    }

    /// <param name="style">Formatowanie bieżącego miejsca (tekst pusty).</param>
    private static void Append(ContainerInline? container, Span style, List<Span> spans)
    {
        if (container is null)
        {
            return;
        }

        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    Add(literal.Content.ToString(), style, spans);
                    break;
                case LineBreakInline lineBreak:
                    Add(lineBreak.IsHard ? "\n" : " ", style, spans);
                    break;
                case LinkDelimiterInline unmatched:
                    // Niesparowany „[”: zwykły tekst, a dalszy tekst jest jego dziećmi.
                    Add(unmatched.IsImage ? "![" : "[", style, spans);
                    Append(unmatched, style, spans);
                    break;
                case EmphasisInline emphasis:
                    Append(emphasis, emphasis.DelimiterCount >= 2 ? style with { Bold = true } : style with { Italic = true }, spans);
                    break;
                case LinkInline { IsImage: false } link:
                    Append(link, style with { Link = LinkOf(link.Url ?? "") }, spans);
                    break;
                case TaskList or LinkInline:
                    break;
            }
        }
    }

    private static void Add(string text, Span style, List<Span> spans)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (spans.Count > 0 && spans[^1].HasSameFormatting(style))
        {
            spans[^1] = spans[^1] with { Text = spans[^1].Text + text };
        }
        else
        {
            spans.Add(style with { Text = text });
        }
    }

    /// <summary>Bez białych znaków na początku i końcu całego tekstu (np. spacja za <c>[ ]</c> i przed <c>{#id}</c>).</summary>
    private static List<Span> Trim(List<Span> spans)
    {
        while (spans.Count > 0 && string.IsNullOrWhiteSpace(spans[0].Text))
        {
            spans.RemoveAt(0);
        }

        while (spans.Count > 0 && string.IsNullOrWhiteSpace(spans[^1].Text))
        {
            spans.RemoveAt(spans.Count - 1);
        }

        if (spans.Count > 0)
        {
            spans[0] = spans[0] with { Text = spans[0].Text.TrimStart() };
            spans[^1] = spans[^1] with { Text = spans[^1].Text.TrimEnd() };
        }

        return spans;
    }
}
