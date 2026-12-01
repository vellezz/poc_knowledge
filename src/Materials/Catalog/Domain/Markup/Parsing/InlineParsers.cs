using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>
/// Id na końcu pozycji listy do odhaczania (<c>- [ ] tekst {#id}</c>; id trafia do akapitu pozycji)
/// i nagłówka podkreślonego <c>---</c> (<c>Tytuł {#id}</c>; nagłówki <c>##</c> obsługuje hak w parserze nagłówków).
/// Reguły nawiasu: <see cref="TrailingAttributes.TryFind"/>.
/// </summary>
internal sealed class TrailingIdParser : InlineParser
{
    public TrailingIdParser() => OpeningCharacters = ['{'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var isChecklistItem = processor.Block is ParagraphBlock { Parent: ListItemBlock } && processor.Root?.FirstChild is TaskList;
        if (!isChecklistItem && processor.Block is not HeadingBlock { IsSetext: true })
        {
            return false;
        }

        var precededByWhitespace = slice.Start > 0 && char.IsWhiteSpace(slice.Text[slice.Start - 1]);
        if (TrailingAttributes.TryFind(slice.AsSpan(), precededByWhitespace, out var start, out var attributes) && start == 0)
        {
            processor.Block!.SetMarkupAttributes(attributes);
            slice.Start = slice.End + 1;
            return true;
        }

        return TryMatchStrayGroup(processor, ref slice);
    }

    /// <summary>
    /// <c>{#…}</c> na końcu linii, która nie jest ostatnią linią pozycji (nagłówka): to nie jest id całości,
    /// a jako zwykły tekst trafiłoby do treści. Staje się węzłem <see cref="StrayIdGroupInline"/>, który walidator odrzuca.
    /// </summary>
    private static bool TryMatchStrayGroup(InlineProcessor processor, ref StringSlice slice)
    {
        var text = slice.AsSpan();
        var lineEnd = text.IndexOfAny('\r', '\n');
        if (lineEnd < 0)
        {
            return false;
        }

        var group = text[..lineEnd].TrimEnd();
        if (group is not ['{', '#', .., '}'] || group.LastIndexOf('{') != 0)
        {
            return false;
        }

        var start = slice.Start;
        var position = processor.GetSourcePosition(start, out var line, out var column);
        if (processor.Block is HeadingBlock { IsSetext: true } heading)
        {
            // W nagłówku podkreślonym Markdig podaje linie liczone od linii podkreślenia (Block.Line), więc linię
            // wylicza się z tekstu nagłówka: pierwsza linia tekstu + liczba końców linii przed nawiasem.
            var content = slice.Text.AsSpan(0, slice.End + 1);
            line = heading.Line - (content.Count('\n') + 1) + content[..start].Count('\n');
        }

        processor.Inline = new StrayIdGroupInline
        {
            Span = new SourceSpan(position, processor.GetSourcePosition(start + group.Length - 1)),
            Line = line,
            Column = column,
        };
        slice.Start += group.Length;
        return true;
    }
}

/// <summary>Nawias <c>{#…}</c> kończący linię, która nie jest ostatnią linią pozycji listy do odhaczania lub nagłówka.</summary>
internal sealed class StrayIdGroupInline : LeafInline;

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
