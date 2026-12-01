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
    /// <summary>Domyślny limit buforowanej odpowiedzi serwisu: 64 MiB (uzasadnienie w <see cref="MaxResponseBodyBytes"/>).</summary>
    public const long DefaultMaxResponseBodyBytes = 64L * 1024 * 1024;

    public string? BaseAddress { get; set; }

    /// <summary>
    /// Największe ciało odpowiedzi serwisu, które BFF wczyta (<see cref="ResponseBufferingHandler"/>); większe → 502
    /// <c>downstream.response_too_large</c>. Domyślnie 64 MiB: największe prawidłowe odpowiedzi to szczegóły/paczka
    /// offline (treść zapisywana do 2 MiB markdownu → kilka MiB JSON-u) i pełna synchronizacja (podsumowania ~1–2 KiB
    /// na materiał, 10 000 materiałów ≈ 20 MiB) — limit ma kilkukrotny zapas, a chroni pamięć BFF-a przed odpowiedzią bez końca.
    /// </summary>
    [Range(1, long.MaxValue)]
    public long MaxResponseBodyBytes { get; set; } = DefaultMaxResponseBodyBytes;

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
