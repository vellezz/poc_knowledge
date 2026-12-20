using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Media.Application.Ports;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Storage;

public sealed class AzureBlobMediaStorage : IMediaStorage, IStorageProbe
{
    private const int MaxErrorRetry = 2;

    private const int PartSizeBytes = 8 * 1024 * 1024;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan MaxValidity = TimeSpan.FromDays(7);

    private readonly BlobContainerClient _container;
    private readonly Uri? _publicEndpoint;
    private readonly TimeProvider _clock;

    public AzureBlobMediaStorage(IOptions<AzureBlobStorageOptions> options, TimeProvider clock)
    {
        var value = options.Value;
        _clock = clock;
        _container = new BlobContainerClient(value.ConnectionString, value.Container, new BlobClientOptions
        {
            Retry = { MaxRetries = MaxErrorRetry, NetworkTimeout = RequestTimeout },
        });
        _publicEndpoint = string.IsNullOrWhiteSpace(value.PublicEndpoint) ? null : new Uri(value.PublicEndpoint);
    }

    // The blocks are sent one at a time and appear as the blob only when the last one is committed, so a failed read leaves nothing.
    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await _container.GetBlobClient(key).UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            TransferOptions = new StorageTransferOptions
            {
                InitialTransferSize = PartSizeBytes,
                MaximumTransferSize = PartSizeBytes,
                MaximumConcurrency = 1,
            },
        }, ct);
    }

    public Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
        => Task.FromResult(Public(Sign(key, validFor, purpose)));

    public Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct)
        => Task.FromResult(Sign(key, validFor, UrlPurpose.View).AbsoluteUri);

    public async Task<StoredObject> OpenReadAsync(string key, CancellationToken ct)
    {
        var stored = (await _container.GetBlobClient(key).DownloadStreamingAsync(cancellationToken: ct)).Value;
        return new StoredObject(stored.Content, stored.Details.ContentLength);
    }

    private Uri Sign(string key, TimeSpan validFor, UrlPurpose purpose)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validFor, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(validFor, MaxValidity);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, _clock.GetUtcNow().Add(validFor))
        {
            BlobContainerName = _container.Name,
            BlobName = key,
        };
        if (purpose == UrlPurpose.Download || Media.Domain.MediaKey.RunsScripts(key)) sas.ContentDisposition = "attachment";
        return _container.GetBlobClient(key).GenerateSasUri(sas);
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
        => await _container.GetBlobClient(key).DeleteIfExistsAsync(cancellationToken: ct);

    public async Task ProbeAsync(CancellationToken ct)
        => await _container.GetPropertiesAsync(cancellationToken: ct);

    // The signature covers the account, the container and the blob, not the host.
    private Uri Public(Uri url)
    {
        if (_publicEndpoint is null) return url;
        return new UriBuilder(url) { Scheme = _publicEndpoint.Scheme, Host = _publicEndpoint.Host, Port = _publicEndpoint.Port }.Uri;
    }
}
