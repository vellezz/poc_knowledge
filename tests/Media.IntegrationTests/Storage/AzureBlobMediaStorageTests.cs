using Media.Application.Ports;
using Media.Infrastructure.Storage;

namespace Media.IntegrationTests.Storage;

public sealed class AzureBlobMediaStorageTests(AzuriteFixture fixture) : MediaStorageContract, IClassFixture<AzuriteFixture>
{
    private readonly AzureBlobMediaStorage _storage = fixture.CreateStorage();

    protected override IMediaStorage Storage => _storage;

    protected override string PublicEndpoint => fixture.Options.PublicEndpoint!;

    [Fact]
    public async Task The_probe_notices_a_missing_container_and_does_not_create_it()
    {
        await _storage.Invoking(s => s.ProbeAsync(Ct)).Should().NotThrowAsync();
        var missing = fixture.CreateStorage(new AzureBlobStorageOptions { ConnectionString = fixture.Options.ConnectionString, Container = "missing" });

        await missing.Invoking(s => s.ProbeAsync(Ct)).Should().ThrowAsync<Exception>();
        await missing.Invoking(s => s.ProbeAsync(Ct)).Should().ThrowAsync<Exception>();
    }
}
