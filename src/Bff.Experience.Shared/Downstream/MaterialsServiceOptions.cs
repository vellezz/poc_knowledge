using System.ComponentModel.DataAnnotations;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Konfiguracja <c>Downstream:Materials</c>: adres serwisu materiałów (bezwzględny URI http/https). Sprawdzana przy
/// starcie hosta (<c>ValidateOnStart</c>), tak jak <c>Auth:*</c> — host z pustym albo złym adresem nie wstaje, zamiast
/// odpowiadać 500 na każde żądanie przy zdrowym <c>/health/live</c>. Opcjonalna podsekcja <c>Resilience</c> nadpisuje
/// ustawienia odporności (<see cref="MaterialsClient"/>).
/// </summary>
public sealed class MaterialsServiceOptions : IValidatableObject
{
    public string? BaseAddress { get; set; }

    /// <summary>Adres po sprawdzeniu (wołany tylko po udanej walidacji).</summary>
    public Uri BaseUri() => new(BaseAddress!, UriKind.Absolute);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Uri.TryCreate(BaseAddress, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            yield return new ValidationResult(
                $"'{MaterialsClient.ConfigurationSection}:BaseAddress' musi być bezwzględnym adresem http albo https (jest: '{BaseAddress}').",
                [nameof(BaseAddress)]);
        }
    }
}
