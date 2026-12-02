using System.Text;
using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Materials.Infrastructure.Storage;
using Materials.Infrastructure.Time;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;

namespace Materials.IntegrationTests.Storage;

/// <summary>
/// Kontener SeaweedFS z bramką S3 i jedną tożsamością (bez niej bramka przyjmuje żądania anonimowe, a testy adresów
/// podpisanych nie miałyby sensu). Adres wewnętrzny to nazwa hosta kontenera, publiczny — adres IP pętli zwrotnej, więc
/// podpis liczony dla złego adresu zostałby odrzucony.
/// </summary>
public sealed class SeaweedFsFixture : IAsyncLifetime
{
    private const string AccessKey = "materials-test";
    private const string SecretKey = "materials-test-secret";
    private const int S3Port = 8333;
    private const string IdentitiesPath = "/etc/seaweedfs/s3.json";

    private static readonly byte[] Identities = Encoding.UTF8.GetBytes(
        $$"""{"identities":[{"name":"materials","credentials":[{"accessKey":"{{AccessKey}}","secretKey":"{{SecretKey}}"}],"actions":["Admin","Read","Write","List","Tagging"]}]}""");

    private readonly IContainer _container = new ContainerBuilder("chrislusf/seaweedfs:4.53")
        .WithCommand("server", "-s3", $"-s3.config={IdentitiesPath}", "-dir=/data")
        .WithResourceMapping(Identities, FilePath.Of(IdentitiesPath))
        .WithPortBinding(S3Port, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(S3Port))
        .Build();

    public S3StorageOptions Options { get; private set; } = new();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var port = _container.GetMappedPublicPort(S3Port);
        Options = new S3StorageOptions
        {
            ServiceUrl = $"http://{_container.Hostname}:{port}",
            PublicEndpoint = $"http://127.0.0.1:{port}",
            Bucket = "materials-media",
            AccessKey = AccessKey,
            SecretKey = SecretKey
        };
        await WaitUntilS3IsReadyAsync();
    }

    public S3MediaStorage CreateStorage(S3StorageOptions? options = null)
        => new(Microsoft.Extensions.Options.Options.Create(options ?? Options), new SystemClock(TimeProvider.System));

    public async Task CreateBucketAsync(string bucket, CancellationToken ct)
    {
        using var client = new AmazonS3Client(new BasicAWSCredentials(AccessKey, SecretKey), new AmazonS3Config
        {
            ServiceURL = Options.ServiceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1"
        });
        await client.PutBucketAsync(bucket, ct);
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    // The S3 port opens before the identities are loaded, so the first requests may fail.
    private Task WaitUntilS3IsReadyAsync()
        => new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions { MaxRetryAttempts = 60, Delay = TimeSpan.FromSeconds(1) })
            .Build()
            .ExecuteAsync(async ct => await CreateBucketAsync(Options.Bucket, ct))
            .AsTask();
}
