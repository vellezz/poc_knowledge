using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.RequestCodes;

/// <summary>
/// Jawne parametry żądania czytelnika spoza słownika (400): <c>experience</c> (odczyty i zapis zdarzeń) i <c>language</c>
/// (odczyty). Sprawdza je pierwszy strażnik handlera — kształt kodu i istnienie w słowniku jednym wywołaniem.
/// </summary>
public static class RequestCodeErrors
{
    public const string InvalidExperienceCode = "invalid_experience";
    public const string InvalidLanguageCode = "invalid_language";

    /// <summary>Brak, zły format albo kod spoza słownika experience.</summary>
    public static Failure InvalidExperience(string? code)
        => string.IsNullOrEmpty(code)
            ? Failure.BadRequest(InvalidExperienceCode, "Parametr experience (kod ze słownika experience) jest wymagany.")
            : Failure.BadRequest(InvalidExperienceCode, $"Experience '{code}' nie istnieje w słowniku experience.");

    /// <summary>Brak, zły format albo kod spoza słownika języków.</summary>
    public static Failure InvalidLanguage(string? code)
        => string.IsNullOrEmpty(code)
            ? Failure.BadRequest(InvalidLanguageCode, "Parametr language (kod ze słownika języków) jest wymagany.")
            : Failure.BadRequest(InvalidLanguageCode, $"Język '{code}' nie istnieje w słowniku języków.");
}
