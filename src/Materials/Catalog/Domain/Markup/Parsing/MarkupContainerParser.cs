using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>
/// Blok specjalny <c>:::nazwa{#id pole=wartość}</c> … <c>:::</c>.
/// Linia <c>:::</c> zamyka najgłębszy otwarty blok (gotowe rozszerzenie Markdig zamyka najbardziej zewnętrzny).
/// Samotne <c>:::</c> bez otwartego bloku daje <see cref="StrayClosingFence"/>, żeby walidator mógł je zgłosić.
/// </summary>
internal sealed class MarkupContainerParser : BlockParser
{
    private const int FenceLength = 3;

    public MarkupContainerParser() => OpeningCharacters = [':'];

    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (processor.IsCodeIndent)
        {
            return BlockState.None;
        }

        var line = processor.Line;
        if (!SkipFence(ref line))
        {
            return BlockState.None;
        }

        line.TrimStart();
        line.TrimEnd();

        if (line.IsEmpty)
        {
            processor.NewBlocks.Push(new StrayClosingFence(this)
            {
                Line = processor.LineIndex,
                Column = processor.Column,
                Span = new SourceSpan(processor.Start, processor.Line.End),
            });
            return BlockState.BreakDiscard;
        }

        var text = line.AsSpan();
        var braceIndex = text.IndexOf('{');
        var head = braceIndex < 0 ? text : text[..braceIndex];
        var nameLength = head.IndexOfAny(' ', '\t');
        var name = (nameLength < 0 ? head : head[..nameLength]).ToString();
        var attributes = braceIndex < 0 ? new MarkupAttributes() : AttributeSyntax.Parse(text[braceIndex..]);

        var extra = nameLength < 0 ? ReadOnlySpan<char>.Empty : head[nameLength..].Trim();
        if (!extra.IsEmpty)
        {
            attributes.Problems.Add(new(MarkupErrorCodes.UnknownField, $"Niezrozumiały tekst „{extra}” w linii otwierającej blok; pola zapisuje się w nawiasie {{…}}."));
        }

        processor.NewBlocks.Push(new MarkupContainer(this)
        {
            Name = name,
            Attributes = attributes,
            NameEnd = line.Start + name.Length,
            AttributesStart = braceIndex < 0 ? -1 : line.Start + braceIndex,
            Line = processor.LineIndex,
            Column = processor.Column,
            Span = new SourceSpan(processor.Start, processor.Line.End),
        });
        return BlockState.ContinueDiscard;
    }

    public override BlockState TryContinue(BlockProcessor processor, Block block)
    {
        var container = (MarkupContainer)block;
        if (!processor.IsCodeIndent && !HasOpenInnerContainer(container) && IsClosingFence(processor.Line))
        {
            container.IsClosed = true;
            container.UpdateSpanEnd(processor.Line.End);
            return BlockState.BreakDiscard;
        }

        // Jak w FencedBlockParserBase: oddaj wcięcie blokom wewnętrznym (bez tego listy w bloku się nie zagnieżdżają).
        processor.GoToColumn(processor.ColumnBeforeIndent);
        return BlockState.Continue;
    }

    private static bool IsClosingFence(StringSlice line) => SkipFence(ref line) && line.IsEmptyOrWhitespace();

    public override bool Close(BlockProcessor processor, Block block)
    {
        if (block is MarkupContainer container)
        {
            container.IsFinished = true;
        }

        return true;
    }

    private static bool SkipFence(ref StringSlice line)
    {
        var count = 0;
        while (line.CurrentChar == ':')
        {
            count++;
            line.NextChar();
        }

        return count >= FenceLength;
    }

    private static bool HasOpenInnerContainer(ContainerBlock container)
    {
        // Block.IsOpen nie nadaje się: Markdig zeruje je wszystkim blokom przed wołaniem TryContinue dla linii.
        for (var child = container.LastChild; child is ContainerBlock inner; child = inner.LastChild)
        {
            if (inner is MarkupContainer { IsFinished: false })
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Linia <c>:::</c>, która nie zamyka żadnego otwartego bloku.</summary>
internal sealed class StrayClosingFence(BlockParser parser) : LeafBlock(parser);
