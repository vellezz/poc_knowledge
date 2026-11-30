using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Materials.Markup.Parsing;

/// <summary>Id na końcu pozycji listy do odhaczania: <c>- [ ] tekst {#id}</c>. Id trafia do akapitu pozycji.</summary>
internal sealed class ChecklistItemIdParser : InlineParser
{
    public ChecklistItemIdParser() => OpeningCharacters = ['{'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (processor.Block is not ParagraphBlock { Parent: ListItemBlock } paragraph
            || processor.Root?.FirstChild is not TaskList)
        {
            return false;
        }

        var text = slice.AsSpan();
        var close = text.IndexOf('}');
        if (close < 0 || !text[(close + 1)..].IsWhiteSpace())
        {
            return false;
        }

        paragraph.SetMarkupAttributes(AttributeSyntax.Parse(text[..(close + 1)]));
        slice.Start = slice.End + 1;
        return true;
    }
}

/// <summary>
/// Cel linku, którego Markdig nie uznał za link, bo ma spację lub inny błąd: <c>[x](content:Zły Kod)</c>.
/// Bez tego taki zapis przeszedłby walidację jako zwykły tekst i trafił do czytelnika w surowej postaci.
/// </summary>
internal sealed class MalformedLinkInline : LeafInline
{
    public required string Target { get; init; }
}

internal sealed class MalformedLinkParser : InlineParser
{
    public MalformedLinkParser() => OpeningCharacters = ['('];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (processor.Inline is not LiteralInline literal
            || literal.Content.IsEmpty
            || literal.Content.Text[literal.Content.End] != ']'
            || (literal.IsFirstCharacterEscaped && literal.Content.Length == 1) // \]
            || !HasOpeningBracket(literal))
        {
            return false;
        }

        var text = slice.AsSpan();
        var close = text.IndexOfAny(')', '\n', '\r');
        if (close < 0 || text[close] != ')')
        {
            return false;
        }

        var start = slice.Start;
        processor.Inline = new MalformedLinkInline
        {
            Target = text[1..close].ToString(),
            Span = new SourceSpan(processor.GetSourcePosition(start, out var line, out var column), processor.GetSourcePosition(start + close)),
            Line = line,
            Column = column,
        };
        slice.Start += close + 1;
        return true;
    }

    private static bool HasOpeningBracket(Inline literal)
    {
        for (Inline? inline = literal; inline is not null; inline = inline.PreviousSibling)
        {
            // Pomija znak \[ (pierwszy znak literału oznaczony jako poprzedzony ukośnikiem).
            if (inline is LiteralInline { Content: var content } bracket
                && content.AsSpan()[(bracket.IsFirstCharacterEscaped ? 1 : 0)..].Contains('['))
            {
                return true;
            }
        }

        return false;
    }
}
