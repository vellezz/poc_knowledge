using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Markup.Parsing;

/// <summary>
/// Id na końcu nagłówka: <c>## Tytuł {#id}</c>. Podpinane pod <see cref="HeadingBlockParser.TryParseAttributes"/>
/// w miejsce GenericAttributes, który gubi id jednoznakowe i niepoprawne (zostawia je w tekście nagłówka).
/// </summary>
internal static class TrailingAttributes
{
    public static bool TryParseHeading(BlockProcessor processor, ref StringSlice slice, IBlock block)
    {
        var text = slice.AsSpan().TrimEnd();
        var braceIndex = FindTrailingBrace(text);
        if (braceIndex < 0)
        {
            return false;
        }

        block.SetMarkupAttributes(AttributeSyntax.Parse(text[braceIndex..]));
        slice.End = slice.Start + braceIndex - 1;
        slice.TrimEnd();
        return true;
    }

    /// <summary>Pozycja <c>{</c> nawiasu, który kończy tekst i stoi na początku albo po spacji; -1, gdy go nie ma.</summary>
    public static int FindTrailingBrace(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || text[^1] != '}')
        {
            return -1;
        }

        var braceIndex = text.LastIndexOf('{');
        return braceIndex == 0 || (braceIndex > 0 && char.IsWhiteSpace(text[braceIndex - 1])) ? braceIndex : -1;
    }
}
