using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace Materials.Infrastructure.Markup.Model;

internal static class SpanBuilder
{
    private static readonly string[] CodeSchemes = ["content", "cite", "term"];

    public static IReadOnlyList<Span> Build(ContainerInline? inlines)
    {
        var spans = new List<Span>();
        Append(inlines, new Span(""), spans);
        return Trim(spans);
    }

    public static string PlainText(ContainerInline? inlines) => string.Concat(Build(inlines).Select(span => span.Text));

    public static SpanLink LinkOf(string url)
    {
        if (url.StartsWith('#'))
        {
            return new SpanLink(SpanLink.Place, url[1..]);
        }

        var colon = url.IndexOf(':');
        var scheme = colon < 0 ? "" : url[..colon];
        return CodeSchemes.Contains(scheme, StringComparer.Ordinal)
            ? new SpanLink(scheme, url[(colon + 1)..])
            : new SpanLink(SpanLink.Url, url);
    }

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
                    Add(unmatched.IsImage ? "![" : "[", style, spans);
                    Append(unmatched, style, spans);
                    break;
                case EmphasisInline emphasis:
                    Append(emphasis, emphasis.DelimiterCount >= 2 ? style with { Bold = true } : style with { Italic = true }, spans);
                    break;
                case LinkInline { IsImage: false } link:
                    Append(link, style with { Link = LinkOf(link.Url ?? "") with { Line = link.Line + 1 } }, spans);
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
