using Materials.Domain.Codes;

namespace Materials.Domain.Tests;

/// <summary>Typed codes for test data, so a sample reads like the text it stands for.</summary>
internal static class Codes
{
    public static ExperienceCode Exp(string code) => ExperienceCode.Create(code).Value;

    public static LanguageCode Lang(string code) => LanguageCode.Create(code).Value;
}
