using Materials.Domain.Codes;

namespace Materials.IntegrationTests;

/// <summary>Typed codes for rows and commands built by tests.</summary>
internal static class Codes
{
    public static ExperienceCode Exp(string code) => ExperienceCode.Create(code).Value;

    public static LanguageCode Lang(string code) => LanguageCode.Create(code).Value;
}
