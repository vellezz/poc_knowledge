using Materials.Domain.Codes;

namespace Materials.Application.Tests;

/// <summary>
/// Typed codes for test data. <c>Exp</c>/<c>Lang</c>/<c>Dict</c> take well-formed text; the <c>…Param</c> forms map any
/// text the way the API edge does (malformed or missing becomes <c>null</c>), for tests of what a handler does with it.
/// </summary>
internal static class Codes
{
    public static ExperienceCode Exp(string code) => ExperienceCode.Create(code).Value;

    public static LanguageCode Lang(string code) => LanguageCode.Create(code).Value;

    public static DictionaryCode Dict(string code) => DictionaryCode.Create(code).Value;

    public static ExperienceCode? ExpParam(string? text) => ExperienceCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static LanguageCode? LangParam(string? text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;

    public static DictionaryCode? DictParam(string? text) => DictionaryCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
