using System.Text.RegularExpressions;

namespace Materials.Infrastructure.Search.Text;

public static partial class Words
{
    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex WordPattern();

    public static IEnumerable<Match> Matches(string text) => WordPattern().Matches(text);

    public static IReadOnlyList<string> Split(string text) => [.. Matches(text).Select(m => m.Value)];
}
