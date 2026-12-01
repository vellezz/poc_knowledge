using System.Text.RegularExpressions;

namespace Materials.Catalog.Infrastructure.Search.Text;

/// <summary>Podział tekstu na słowa: ciągi liter (z ich znakami łączącymi) i cyfr; reszta to separatory.</summary>
public static partial class Words
{
    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex WordPattern();

    public static IEnumerable<Match> Matches(string text) => WordPattern().Matches(text);

    public static IReadOnlyList<string> Split(string text) => [.. Matches(text).Select(m => m.Value)];
}
