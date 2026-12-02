using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.BuildingBlocks.RequestCodes;

public static class RequestCodeErrors
{
    public const string InvalidExperienceCode = "invalid_experience";
    public const string InvalidLanguageCode = "invalid_language";

    public static Failure InvalidExperience(ExperienceCode? code)
        => code is { } c
            ? Failure.BadRequest(InvalidExperienceCode, $"Experience '{c}' nie istnieje w słowniku experience.")
            : Failure.BadRequest(InvalidExperienceCode, "Parametr experience (kod ze słownika experience) jest wymagany i musi mieć poprawny format.");

    public static Failure InvalidLanguage(LanguageCode? code)
        => code is { } c
            ? Failure.BadRequest(InvalidLanguageCode, $"Język '{c}' nie istnieje w słowniku języków.")
            : Failure.BadRequest(InvalidLanguageCode, "Parametr language (kod ze słownika języków) jest wymagany i musi mieć poprawny format.");
}
