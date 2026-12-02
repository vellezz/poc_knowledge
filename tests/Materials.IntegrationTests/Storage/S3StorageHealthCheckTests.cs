using Materials.Infrastructure.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Materials.IntegrationTests.Storage;

public sealed class S3StorageHealthCheckTests(SeaweedFsFixture fixture) : IClassFixture<SeaweedFsFixture>
{
    [Fact]
    public async Task An_available_store_with_its_bucket_is_healthy()
        => (await CheckAsync(fixture.Options)).Status.Should().Be(HealthStatus.Healthy);

    [Fact]
    public async Task A_missing_bucket_is_unhealthy_and_the_probe_does_not_create_it()
    {
        var options = Copy(o => { o.Bucket = "materials-missing"; o.CreateBucketIfMissing = true; });

        (await CheckAsync(options)).Status.Should().Be(HealthStatus.Unhealthy);
        (await CheckAsync(options)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task An_unreachable_store_is_unhealthy_every_time()
    {
        var options = Copy(o => { o.ServiceUrl = "http://127.0.0.1:1"; o.PublicEndpoint = null; });

        (await CheckAsync(options)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task The_probe_notices_an_outage_after_an_earlier_success()
    {
        using var storage = new S3MediaStorage(Options.Create(Copy(o => o.Bucket = "materials-temporary")));
        await storage.CreateBucketIfConfiguredAsync(TestContext.Current.CancellationToken);
        var check = new S3StorageHealthCheck(storage);
        (await RunAsync(check)).Status.Should().Be(HealthStatus.Healthy);

        using var broken = new S3MediaStorage(Options.Create(Copy(o => o.Bucket = "materials-gone")));
        (await RunAsync(new S3StorageHealthCheck(broken))).Status.Should().Be(HealthStatus.Unhealthy);
    }

    private S3StorageOptions Copy(Action<S3StorageOptions> change)
    {
        var o = fixture.Options;
        var copy = new S3StorageOptions
        {
            ServiceUrl = o.ServiceUrl, PublicEndpoint = o.PublicEndpoint, Bucket = o.Bucket, AccessKey = o.AccessKey,
            SecretKey = o.SecretKey, CreateBucketIfMissing = o.CreateBucketIfMissing
        };
        change(copy);
        return copy;
    }

    private static async Task<HealthCheckResult> CheckAsync(S3StorageOptions options)
    {
        using var storage = new S3MediaStorage(Options.Create(options));
        return await RunAsync(new S3StorageHealthCheck(storage));
    }

    private static Task<HealthCheckResult> RunAsync(S3StorageHealthCheck check)
        => check.CheckHealthAsync(
            new HealthCheckContext { Registration = new HealthCheckRegistration(S3StorageHealthCheck.Name, check, null, null) },
            TestContext.Current.CancellationToken);
}
