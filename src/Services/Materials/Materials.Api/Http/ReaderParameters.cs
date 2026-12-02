using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

/// <summary>
/// Wymagane parametry odczytu czytelnika (<c>/v1/catalog/…</c>, odczyty <c>/v1/me/…</c>): experience i język. Podaje je
/// BFF (experience to stała BFF-a, język ustala BFF); akcja zamienia je na kody (<see cref="RequestCodes"/>) i przekazuje do zapytania, a sprawdza je ze
/// słownikami handler. <c>[Required]</c> opisuje kontrakt (OpenAPI) — MVC niczego tu nie waliduje.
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
}
