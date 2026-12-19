using Azure.Storage.Blobs;
using Media.Infrastructure.Storage;
using Testcontainers.Azurite;

namespace Media.IntegrationTests.Storage;

public sealed class AzuriteFixture : IAsyncLifetime
{
    private readonly AzuriteContainer _container = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest")
        .WithCommand("--skipApiVersionCheck")
        .Build();

    public AzureBlobStorageOptions Options { get; private set; } = new();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var connection = _container.GetConnectionString();
        var account = new BlobServiceClient(connection);
        await account.CreateBlobContainerAsync("media");
        Options = new AzureBlobStorageOptions
        {
            ConnectionString = connection,
            Container = "media",
            PublicEndpoint = $"http://localhost:{account.Uri.Port}", // the connection string says 127.0.0.1
        };
    }

    public AzureBlobMediaStorage CreateStorage(AzureBlobStorageOptions? options = null)
        => new(Microsoft.Extensions.Options.Options.Create(options ?? Options), TimeProvider.System);

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
