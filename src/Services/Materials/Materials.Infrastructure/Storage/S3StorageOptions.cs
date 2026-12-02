using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Storage;

/// <summary>Sekcja konfiguracji <c>Storage</c>: magazyn z API S3 (SeaweedFS). Brak sekcji wyłącza magazyn.</summary>
public sealed class S3StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Adres interfejsu S3, pod którym serwis łączy się z magazynem (wewnętrzny).</summary>
    [Required]
    public string ServiceUrl { get; set; } = string.Empty;

    /// <summary>
    /// Adres interfejsu S3 widoczny dla aplikacji (stały, z szyfrowaniem): podpis adresów tymczasowych jest liczony dla
    /// niego. Pusty oznacza <see cref="ServiceUrl"/>.
    /// </summary>
    public string? PublicEndpoint { get; set; }

    [Required]
    public string Bucket { get; set; } = string.Empty;

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;
}
