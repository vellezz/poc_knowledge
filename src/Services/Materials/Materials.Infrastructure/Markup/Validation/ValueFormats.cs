using System.Text.RegularExpressions;

namespace Materials.Infrastructure.Markup.Validation;

internal static partial class ValueFormats
{
    public const string CodeRule = "dozwolone są litery łacińskie bez znaków diakrytycznych, cyfry i myślnik";
    public const string ExternalIdRule = "identyfikator to GUID zapisany jako 22 znaki base62 (0-9, A-Z, a-z)";
    public const string ContentIdRule = "identyfikator materiału to GUID zapisany z myślnikami (xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx)";

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex CodePattern();

    public static bool IsCode(string value) => CodePattern().IsMatch(value);

    public static bool IsContentId(string value) => Guid.TryParseExact(value, "D", out _);

    public static bool IsHttpsUrl(string value) =>
        !value.Any(char.IsWhiteSpace)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Length > 0;
}
