using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Shared.Http;

/// <summary>
/// Wymagane parametry odczytu czytelnika (<c>/v1/catalog/…</c>, odczyty <c>/v1/me/…</c>): experience i język. Podaje je
/// BFF (experience to stała BFF-a, język ustala BFF); serwis sprawdza je ze słownikami, zanim zawoła handler
/// (<see cref="ReaderParametersFilter"/>). <c>[Required]</c> opisuje kontrakt (OpenAPI) — MVC niczego tu nie waliduje.
/// </summary>
public sealed class ReaderParameters
{
    /// <summary>Kod experience ze słownika (np. <c>mental</c>); brak albo nieznany to 400 <c>invalid_experience</c>.</summary>
    [FromQuery(Name = "experience")]
    [Required]
    public string? Experience { get; init; }

    /// <summary>Kod języka ze słownika (np. <c>pl</c>); brak albo nieznany to 400 <c>invalid_language</c>.</summary>
    [FromQuery(Name = "language")]
    [Required]
    public string? Language { get; init; }

    /// <summary>Experience po sprawdzeniu przez <see cref="ReaderParametersFilter"/> (akcja wołana tylko z poprawnym).</summary>
    public string CheckedExperience() => Experience ?? throw new InvalidOperationException("Parametry czytelnika bez sprawdzenia.");

    /// <summary>Język po sprawdzeniu przez <see cref="ReaderParametersFilter"/>.</summary>
    public string CheckedLanguage() => Language ?? throw new InvalidOperationException("Parametry czytelnika bez sprawdzenia.");
}
