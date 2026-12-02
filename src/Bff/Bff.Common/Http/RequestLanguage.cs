using System.Text.RegularExpressions;

namespace Bff.Common.Http;

public static partial class RequestLanguage
{
    [GeneratedRegex("^[a-z0-9-]{1,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageCode();

    public static string FromAcceptLanguage(string? acceptLanguage)
        => acceptLanguage is not null && LanguageCode().IsMatch(acceptLanguage) ? acceptLanguage : string.Empty;
}
