using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Język żądania z nagłówka <c>Accept-Language</c> według ścisłych reguł, które przed R4 stosował serwis
/// (<c>RequestContext.TryEstablish</c>, commit <c>b7ee04d</c>): dokładnie jeden nagłówek z dokładnie jednym kodem
/// <c>^[a-z0-9-]{1,10}$</c> — bez listy (<c>pl, en</c>), wag (<c>pl;q=0.9</c>), regionu wielkimi literami
/// (<c>pl-PL</c>), wielkich liter (<c>PL</c>), <c>*</c> i pustej wartości. Istnienie kodu w słowniku sprawdza serwis
/// (nowy język w słowniku działa bez wdrożenia BFF-a).
/// </summary>
public static partial class AcceptLanguage
{
    [GeneratedRegex("^[a-z0-9-]{1,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageCode();

    /// <summary>Kod języka albo <c>null</c>, gdy nagłówka nie ma lub nie spełnia reguł.</summary>
    public static string? Resolve(IHeaderDictionary headers)
    {
        var values = headers.AcceptLanguage;
        return values.Count == 1 && values[0] is { } language && LanguageCode().IsMatch(language) ? language : null;
    }
}
