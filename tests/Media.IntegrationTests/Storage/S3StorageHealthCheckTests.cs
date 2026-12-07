using Media.Application.Ports;
using Media.Infrastructure.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Media.IntegrationTests.Storage;

public sealed class S3StorageHealthCheckTests(SeaweedFsFixture fixture) : IClassFixture<SeaweedFsFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_available_store_with_its_bucket_is_healthy()
        => (await CheckAsync(fixture.Options)).Status.Should().Be(HealthStatus.Healthy);

    [Fact]
    public async Task A_missing_bucket_is_unhealthy_and_the_probe_does_not_create_it()
    {
        var options = Copy(o => o.Bucket = "media-missing");

        (await CheckAsync(options)).Status.Should().Be(HealthStatus.Unhealthy);

        using var storage = fixture.CreateStorage(options);
        await storage.Invoking(s => s.ProbeAsync(Ct)).Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task An_unreachable_store_is_unhealthy_every_time()
    {
        var options = Copy(o => { o.ServiceUrl = "http://127.0.0.1:1"; o.PublicEndpoint = null; });

        (await CheckAsync(options)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task The_probe_notices_a_vanished_bucket_after_an_earlier_success()
    {
        await fixture.CreateBucketAsync("media-temporary", Ct);
        using var storage = fixture.CreateStorage(Copy(o => o.Bucket = "media-temporary"));
        (await RunAsync(new S3StorageHealthCheck(storage))).Status.Should().Be(HealthStatus.Healthy);

        using var other = fixture.CreateStorage(Copy(o => o.Bucket = "media-gone"));
        (await RunAsync(new S3StorageHealthCheck(other))).Status.Should().Be(HealthStatus.Unhealthy);
    }

    private S3StorageOptions Copy(Action<S3StorageOptions> change)
    {
        var o = fixture.Options;
        var copy = new S3StorageOptions
        {
            ServiceUrl = o.ServiceUrl, PublicEndpoint = o.PublicEndpoint, Bucket = o.Bucket, AccessKey = o.AccessKey,
            SecretKey = o.SecretKey
        };
        change(copy);
        return copy;
    }

    private async Task<HealthCheckResult> CheckAsync(S3StorageOptions options)
    {
        using var storage = fixture.CreateStorage(options);
        return await RunAsync(new S3StorageHealthCheck(storage));
    }

    private static Task<HealthCheckResult> RunAsync(S3StorageHealthCheck check)
        => check.CheckHealthAsync(
            new HealthCheckContext { Registration = new HealthCheckRegistration(S3StorageHealthCheck.Name, check, null, null) }, Ct);
}
