using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.BuildingBlocks.RequestCodes;

/// <summary>
/// Jawne parametry żądania czytelnika spoza słownika (400): <c>experience</c> (odczyty i zapis zdarzeń) i <c>language</c>
/// (odczyty). Kontroler zamienia tekst na kod (<c>null</c>: brak albo zły format); pierwszy strażnik handlera sprawdza kod
/// ze słownikiem.
/// </summary>
public static class RequestCodeErrors
{
    public const string InvalidExperienceCode = "invalid_experience";
    public const string InvalidLanguageCode = "invalid_language";

    /// <summary>Missing or malformed (<c>null</c>), or a code outside the experience dictionary.</summary>
    public static Failure InvalidExperience(ExperienceCode? code)
        => code is { } c
            ? Failure.BadRequest(InvalidExperienceCode, $"Experience '{c}' nie istnieje w słowniku experience.")
            : Failure.BadRequest(InvalidExperienceCode, "Parametr experience (kod ze słownika experience) jest wymagany i musi mieć poprawny format.");

    /// <summary>Missing or malformed (<c>null</c>), or a code outside the language dictionary.</summary>
    public static Failure InvalidLanguage(LanguageCode? code)
        => code is { } c
            ? Failure.BadRequest(InvalidLanguageCode, $"Język '{c}' nie istnieje w słowniku języków.")
            : Failure.BadRequest(InvalidLanguageCode, "Parametr language (kod ze słownika języków) jest wymagany i musi mieć poprawny format.");
}
