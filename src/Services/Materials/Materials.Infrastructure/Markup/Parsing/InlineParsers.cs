using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Materials.Infrastructure.Markup.Parsing;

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

internal sealed class StrayIdGroupInline : LeafInline;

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
            if (inline is LiteralInline { Content: var content } bracket
                && content.AsSpan()[(bracket.IsFirstCharacterEscaped ? 1 : 0)..].Contains('['))
            {
                return true;
            }
        }

        return false;
    }
}
