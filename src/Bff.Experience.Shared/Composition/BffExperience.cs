using System.Text.RegularExpressions;

namespace Bff.Experience.Shared.Composition;

/// <summary>
/// Experience tego BFF-a — stała hosta (<c>Program.cs</c> BFF-a), nie konfiguracja i nie część żądania. BFF podaje ją
/// serwisowi jako <c>experience</c> w każdym wywołaniu; parametry <c>experience</c>/<c>experiences</c> wysłane przez
/// klienta są <b>ignorowane</b> (kontrolery przekazują wyłącznie wymienione parametry).
/// </summary>
public sealed partial record BffExperience
{
    public BffExperience(string code)
    {
        if (!Format().IsMatch(code))
        {
            throw new ArgumentException($"Kod experience '{code}' nie jest kodem słownika (małe litery, cyfry, '-').", nameof(code));
        }

        Code = code;
    }

    public string Code { get; }

    [GeneratedRegex("^[a-z0-9-]{1,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}
