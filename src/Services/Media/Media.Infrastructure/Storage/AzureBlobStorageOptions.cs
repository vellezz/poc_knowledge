using System.ComponentModel.DataAnnotations;

namespace Media.Infrastructure.Storage;

public sealed class AzureBlobStorageOptions
{
    public const string Section = "Storage:AzureBlob";

    /// <summary>With the account key: the key signs the temporary addresses.</summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    [Required]
    public string Container { get; set; } = string.Empty;

    public string? PublicEndpoint { get; set; }
}
