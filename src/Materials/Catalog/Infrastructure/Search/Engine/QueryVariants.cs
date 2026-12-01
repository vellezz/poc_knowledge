using Materials.Catalog.Infrastructure.Search.Lemmas;
using Materials.Catalog.Infrastructure.Search.Text;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Teksty zapytań federacji (D14):
/// <list type="bullet">
/// <item>tekst użytkownika (ostatnie, może niedokończone słowo działa jako prefiks);</item>
/// <item>ten sam tekst bez znaków diakrytycznych — do pól <c>*Folded</c> (silnik nie sprowadza „ł” do „l”);</item>
/// <item>z lematyzatorem: każde słowo poza ostatnim zastąpione pierwszym lematem (porządek porządkowy), ostatnie bez zmian;</item>
/// <item>z lematyzatorem: jak wyżej, z ostatnim słowem zastąpionym każdym z jego lematów (najwyżej
/// <see cref="MaxLastWordLemmas"/>), żeby pojedyncze „psa” znalazło „pies”.</item>
/// </list>
/// Teksty bez powtórzeń; silnik scala wyniki federacji według trafności i zwraca materiał raz.
/// </summary>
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

    /// <summary>
    /// Tekst użytkownika bez operatorów silnika: cudzysłów (fraza) zastąpiony odstępem, minus na początku słowa
    /// (wykluczenie) usunięty. Odstęp na końcu zostaje obcięty, więc ostatnie słowo nadal działa jako prefiks.
    /// </summary>
    public static string Plain(string text)
        => OperatorPattern().Replace(text.Replace('"', ' '), " ").Trim();

    [System.Text.RegularExpressions.GeneratedRegex(@"(?:^|\s)-+")]
    private static partial System.Text.RegularExpressions.Regex OperatorPattern();

    /// <summary>Lematy zapytania do fragmentu zastępczego: każde słowo i wszystkie jego lematy.</summary>
    public static IReadOnlyCollection<string> Lemmas(string text, ILemmatizer? lemmatizer)
        => [.. Words.Split(text).SelectMany(w => (lemmatizer?.Lemmas(w) ?? []).Append(w.ToLowerInvariant())).Distinct(StringComparer.Ordinal)];
}
