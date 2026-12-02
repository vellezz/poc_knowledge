using Materials.Domain.Codes;

namespace Materials.Api.Http;

/// <summary>
/// Code text from the route, query or body as a value object; <c>null</c> when missing or malformed. The use case picks the
/// response (400 <c>invalid_experience</c>/<c>invalid_language</c>, 404, 422) so its guard order stays the same as for a code
/// outside the dictionary; that is why the controller does not reject the request itself.
/// </summary>
internal static class RequestCodes
{
    public static ExperienceCode? Experience(string? text) => ExperienceCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static LanguageCode? Language(string? text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static DictionaryCode? Dictionary(string? text) => DictionaryCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
