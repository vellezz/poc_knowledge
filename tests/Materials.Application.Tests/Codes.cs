using Materials.Domain.Codes;

namespace Materials.Application.Tests;

internal static class Codes
{
    public static ExperienceCode Exp(string code) => ExperienceCode.Create(code).Ok();

    public static LanguageCode Lang(string code) => LanguageCode.Create(code).Ok();

    public static DictionaryCode Dict(string code) => DictionaryCode.Create(code).Ok();

    public static ExperienceCode? ExpParam(string? text) => ExperienceCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static LanguageCode? LangParam(string? text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static DictionaryCode? DictParam(string? text) => DictionaryCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
