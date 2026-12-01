using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>
/// Id na końcu nagłówka lub pozycji listy do odhaczania: <c>## Tytuł {#id}</c>, <c>- [ ] tekst {#id}</c>.
/// Nawias jest identyfikatorem tylko wtedy, gdy kończy linię, zaczyna się od <c>{#</c> i stoi po spacji;
/// każdy inny nawias (<c>{a, b}</c>) to zwykły tekst. Drugi nawias z id przed nim albo nawias przyklejony
/// do tekstu daje błąd <c>invalid_id</c> — inaczej <c>{#…}</c> zostałby widoczny w tekście.
/// </summary>
internal static class TrailingAttributes
{
    /// <summary>Hak <see cref="HeadingBlockParser.TryParseAttributes"/> dla nagłówków <c>##</c>.</summary>
    public static bool TryParseHeading(BlockProcessor processor, ref StringSlice slice, IBlock block)
    {
        // Wycinek zaczyna się za „## ”, więc nawias na jego początku stoi po spacji. Hak działa przed odcięciem
        // zamykających „##”, więc w „## Tytuł {#id} ##” nawias szuka się także przed nimi.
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

    /// <summary>
    /// Szuka nawiasu z id na końcu <paramref name="text"/>.
    /// </summary>
    /// <param name="precededByWhitespace">Czy znak tuż przed <paramref name="text"/> jest białym znakiem.</param>
    /// <param name="start">Początek pierwszego nawiasu do usunięcia z tekstu (przy dwóch nawiasach — wcześniejszego).</param>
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

    /// <summary>Tekst bez zamykającego ciągu <c>#</c> nagłówka (<c>Tytuł ##</c> → <c>Tytuł</c>; <c>C#</c> zostaje).</summary>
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

    /// <summary>Początek nawiasu <c>{#…}</c>, którym kończy się tekst; -1, gdy tekst tak się nie kończy.</summary>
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
