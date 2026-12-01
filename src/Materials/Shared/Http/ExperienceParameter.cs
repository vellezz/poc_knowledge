using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Shared.Http;

/// <summary>
/// Wymagany parametr zapisu aktywności (<c>POST /v1/me/events</c>): samo experience, bez języka. Sprawdzany ze słownikiem
/// przed handlerem (<see cref="ReaderParametersFilter"/>).
/// </summary>
public sealed class ExperienceParameter
{
    /// <summary>Kod experience ze słownika (np. <c>mental</c>); brak albo nieznany to 400 <c>invalid_experience</c>.</summary>
    [FromQuery(Name = "experience")]
    [Required]
    public string? Experience { get; init; }

    /// <summary>Experience po sprawdzeniu przez <see cref="ReaderParametersFilter"/>.</summary>
    public string CheckedExperience() => Experience ?? throw new InvalidOperationException("Parametr experience bez sprawdzenia.");
}
