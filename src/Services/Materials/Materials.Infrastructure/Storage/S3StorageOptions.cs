using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public const string Section = "Storage";

    [Required]
    public string ServiceUrl { get; set; } = string.Empty;

    public string? PublicEndpoint { get; set; }

    [Required]
    public string Bucket { get; set; } = string.Empty;

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;
}
