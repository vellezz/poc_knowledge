using System.Text.RegularExpressions;

namespace Bff.Common.Http;

/// <summary>
/// Język żądania z nagłówka <c>Accept-Language</c> według ścisłych reguł: dokładnie jeden kod <c>^[a-z0-9-]{1,10}$</c> —
/// bez listy (<c>pl, en</c>, także dwa nagłówki), wag (<c>pl;q=0.9</c>), regionu wielkimi literami (<c>pl-PL</c>), wielkich
/// liter (<c>PL</c>), <c>*</c> i pustej wartości. Istnienie kodu w słowniku sprawdza serwis (nowy język działa bez wdrożenia
/// BFF-a). Nagłówek niespełniający reguł daje pusty kod, więc 400 <c>invalid_language</c> wystawia serwis.
/// </summary>
public static partial class RequestLanguage
{
    [GeneratedRegex("^[a-z0-9-]{1,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageCode();

    /// <summary>Kod języka do parametru <c>language</c> serwisu albo pusty tekst, gdy nagłówka nie ma lub nie spełnia reguł.</summary>
    public static string FromAcceptLanguage(string? acceptLanguage)
        => acceptLanguage is not null && LanguageCode().IsMatch(acceptLanguage) ? acceptLanguage : string.Empty;
}
