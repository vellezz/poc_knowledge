using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Infrastructure.Markup.Parsing;

internal static class TrailingAttributes
{
    public static bool TryParseHeading(BlockProcessor processor, ref StringSlice slice, IBlock block)
    {
        var text = slice.AsSpan();
        if (!TryFind(text, precededByWhitespace: true, out var start, out var attributes)
            && !TryFind(WithoutClosingHashes(text.TrimEnd()), precededByWhitespace: true, out start, out attributes))
        {
            return false;
        }

        block.SetMarkupAttributes(attributes);
        slice.End = slice.Start + start - 1;
        slice.TrimEnd();
        return true;
    }

    public static bool TryFind(ReadOnlySpan<char> text, bool precededByWhitespace, out int start, out MarkupAttributes attributes)
    {
        start = -1;
        attributes = null!;

        var trimmed = text.TrimEnd();
        var groupStart = TrailingIdGroupStart(trimmed);
        if (groupStart < 0)
        {
            return false;
        }

        start = groupStart;
        attributes = AttributeSyntax.Parse(trimmed[groupStart..]);

        var glued = groupStart > 0 ? !char.IsWhiteSpace(trimmed[groupStart - 1]) : !precededByWhitespace;
        if (glued)
        {
            attributes.Problems.Add(new(MarkupErrorCodes.InvalidId, "Nawias z identyfikatorem oddziela się od tekstu spacją: „tekst {#id}”."));
            return true;
        }

        var previous = TrailingIdGroupStart(WithoutClosingHashes(trimmed[..groupStart].TrimEnd()));
        if (previous >= 0)
        {
            start = previous;
            attributes.Problems.Add(new(MarkupErrorCodes.InvalidId, "Na końcu linii może stać tylko jeden nawias z identyfikatorem {#id}."));
        }

        return true;
    }

    private static ReadOnlySpan<char> WithoutClosingHashes(ReadOnlySpan<char> text)
    {
        var hashes = text.Length - text.TrimEnd('#').Length;
        if (hashes == 0)
        {
            return text;
        }

        var rest = text[..^hashes];
        return rest.IsEmpty || char.IsWhiteSpace(rest[^1]) ? rest.TrimEnd() : text;
    }

    private static int TrailingIdGroupStart(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || text[^1] != '}')
        {
            return -1;
        }

        var braceIndex = text.LastIndexOf('{');
        return braceIndex >= 0 && text[braceIndex..].StartsWith("{#") ? braceIndex : -1;
    }
}
