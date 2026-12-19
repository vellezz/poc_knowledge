using Media.Application.Ports;
using Media.Infrastructure.Storage;

namespace Media.IntegrationTests.Storage;

public sealed class S3MediaStorageTests(SeaweedFsFixture fixture) : MediaStorageContract, IClassFixture<SeaweedFsFixture>
{
    private readonly S3MediaStorage _storage = fixture.CreateStorage();

    protected override IMediaStorage Storage => _storage;

    protected override string PublicEndpoint => fixture.Options.PublicEndpoint!;

    public override void Dispose()
    {
        _storage.Dispose();
        base.Dispose();
    }
}
