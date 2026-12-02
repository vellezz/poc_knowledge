using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

/// <summary>
/// Wymagany parametr zapisu aktywności (<c>POST /v1/me/events</c>): samo experience, bez języka. Akcja zamienia go na kod (<see cref="RequestCodes"/>) i przekazuje do
/// przypadku użycia; sprawdza go ze słownikiem handler.
/// </summary>
public sealed class ExperienceParameter
{
    /// <summary>Kod experience ze słownika (np. <c>mental</c>); brak albo nieznany to 400 <c>invalid_experience</c>.</summary>
    [FromQuery(Name = "experience")]
    [Required]
    public string? Experience { get; init; }
}
