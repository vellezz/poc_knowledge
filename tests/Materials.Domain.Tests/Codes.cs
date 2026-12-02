using Materials.Domain.Codes;

namespace Materials.Domain.Tests;

internal static class Codes
{
    public static ExperienceCode Exp(string code) => ExperienceCode.Create(code).Ok();

    public static LanguageCode Lang(string code) => LanguageCode.Create(code).Ok();
}
