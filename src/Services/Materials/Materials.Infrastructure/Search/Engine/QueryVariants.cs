using Materials.Infrastructure.Search.Lemmas;
using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Search.Engine;

internal static partial class QueryVariants
{
    public const int MaxLastWordLemmas = 3;

    public static IReadOnlyList<string> For(string text, ILemmatizer? lemmatizer)
    {
        var plain = Plain(text);
        var variants = new List<string> { plain, TextFolding.Fold(plain) };
        var words = Words.Split(text);
        if (lemmatizer is not null && words.Count > 0)
        {
            var head = words.Take(words.Count - 1).Select(w => lemmatizer.Lemmas(w) is { Count: > 0 } lemmas ? lemmas[0] : w).ToList();
            var last = words[^1];
            variants.Add(string.Join(' ', head.Append(last)));
            variants.AddRange(lemmatizer.Lemmas(last).Take(MaxLastWordLemmas).Select(lemma => string.Join(' ', head.Append(lemma))));
        }

        return [.. variants.Distinct(StringComparer.Ordinal)];
    }

    public static string Plain(string text)
        => OperatorPattern().Replace(text.Replace('"', ' '), " ").Trim();

    [System.Text.RegularExpressions.GeneratedRegex(@"(?:^|\s)-+")]
    private static partial System.Text.RegularExpressions.Regex OperatorPattern();

    public static IReadOnlyCollection<string> Lemmas(string text, ILemmatizer? lemmatizer)
        => [.. Words.Split(text).SelectMany(w => (lemmatizer?.Lemmas(w) ?? []).Append(w.ToLowerInvariant())).Distinct(StringComparer.Ordinal)];
}
