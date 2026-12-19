using System.ComponentModel.DataAnnotations;

namespace Media.Infrastructure.Storage;

/// <summary>A DFS (CIFS/SMB) share mounted into the pod as a disk.</summary>
public sealed class DfsStorageOptions
{
    public const string Section = "Storage:Dfs";

    public const int SigningKeyMinBytes = 32;

    [Required]
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Signs the temporary addresses of the files; the same one in every instance.</summary>
    public string UrlSigningKey { get; set; } = string.Empty;
}
