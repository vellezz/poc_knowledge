namespace Media.Infrastructure.Storage;

/// <summary>The storage of a deployment, chosen by <c>Storage:Provider</c>; the settings of each one are in its own subsection.</summary>
public enum StorageProvider
{
    S3,

    AzureBlob,

    Dfs,
}
