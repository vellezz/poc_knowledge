using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.BuildingBlocks.RequestCodes;

// The contract fixes 400 invalid_experience / invalid_language for a missing, malformed or unknown code;
// what the value object said about the format travels in errors[].
public static class RequestCodeErrors
{
    public const string InvalidExperienceCode = "invalid_experience";
    public const string InvalidLanguageCode = "invalid_language";

    public static Failure InvalidExperience(Failure invalid)
        => new(FailureKind.BadRequest, InvalidExperienceCode, "Parametr experience (kod ze słownika experience) jest wymagany i musi mieć poprawny format.", invalid.Errors);

    public static Failure UnknownExperience(ExperienceCode code)
        => Failure.BadRequest(InvalidExperienceCode, $"Experience '{code}' nie istnieje w słowniku experience.");

    public static Failure InvalidLanguage(Failure invalid)
        => new(FailureKind.BadRequest, InvalidLanguageCode, "Parametr language (kod ze słownika języków) jest wymagany i musi mieć poprawny format.", invalid.Errors);

    public static Failure UnknownLanguage(LanguageCode code)
        => Failure.BadRequest(InvalidLanguageCode, $"Język '{code}' nie istnieje w słowniku języków.");
}
