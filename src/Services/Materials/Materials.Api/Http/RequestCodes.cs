using Materials.Domain.Codes;

namespace Materials.Api.Http;

internal static class RequestCodes
{
    public static ExperienceCode? Experience(string? text) => ExperienceCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static LanguageCode? Language(string? text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static DictionaryCode? Dictionary(string? text) => DictionaryCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
