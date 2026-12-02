using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Materials.Application.Abstractions.Storage;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Storage;

/// <summary>
/// <see cref="IMediaStorage"/> na API S3 (SeaweedFS): adresowanie ścieżką (<c>ForcePathStyle</c>), bez ACL i bez założeń
/// o regionach AWS. Operacje idą adresem wewnętrznym (<see cref="S3StorageOptions.ServiceUrl"/>), a podpisane adresy są
/// liczone dla <see cref="S3StorageOptions.PublicEndpoint"/>, bo podpis obejmuje nazwę hosta.
/// </summary>
public sealed class S3MediaStorage : IMediaStorage, IDisposable
{
    // Podpis SigV4 wymaga nazwy regionu; SeaweedFS jej nie sprawdza.
    private const string SigningRegion = "us-east-1";

    private readonly AmazonS3Client _client;
    private readonly AmazonS3Client _publicClient;
    private readonly Protocol _publicProtocol;
    private readonly string _bucket;
    private readonly SemaphoreSlim _bucketGate = new(1, 1);
    private bool _bucketReady;

    public S3MediaStorage(IOptions<S3StorageOptions> options)
    {
        var value = options.Value;
        _bucket = value.Bucket;
        _client = CreateClient(value, value.ServiceUrl);
        var publicEndpoint = string.IsNullOrWhiteSpace(value.PublicEndpoint) ? value.ServiceUrl : value.PublicEndpoint;
        _publicClient = CreateClient(value, publicEndpoint);
        // Adres podpisany domyślnie dostaje https; ma mieć schemat adresu publicznego.
        _publicProtocol = new Uri(publicEndpoint).Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;
    }

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await EnsureBucketAsync(ct);
        await _client.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = key, InputStream = content, ContentType = contentType }, ct);
    }

    public async Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Protocol = _publicProtocol,
            Expires = DateTime.UtcNow.Add(validFor)
        };
        if (purpose == UrlPurpose.Download) request.ResponseHeaderOverrides.ContentDisposition = "attachment";
        return new Uri(await _publicClient.GetPreSignedURLAsync(request));
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
    {
        await EnsureBucketAsync(ct);
        await _client.DeleteObjectAsync(_bucket, key, ct);
    }

    /// <summary>Sprawdza łączność z magazynem i istnienie kubełka (tworzy go, gdy brakuje).</summary>
    internal Task PingAsync(CancellationToken ct) => EnsureBucketAsync(ct);

    public void Dispose()
    {
        _client.Dispose();
        _publicClient.Dispose();
        _bucketGate.Dispose();
    }

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        if (_bucketReady) return;
        await _bucketGate.WaitAsync(ct);
        try
        {
            if (_bucketReady) return;
            try
            {
                await _client.PutBucketAsync(_bucket, ct);
            }
            catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.Conflict)
            {
                // Kubełek już istnieje (BucketAlreadyOwnedByYou).
            }
            _bucketReady = true;
        }
        finally
        {
            _bucketGate.Release();
        }
    }

    private static AmazonS3Client CreateClient(S3StorageOptions options, string serviceUrl)
        => new(new BasicAWSCredentials(options.AccessKey, options.SecretKey), new AmazonS3Config
        {
            ServiceURL = serviceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = SigningRegion,
            // SeaweedFS nie obsługuje sum kontrolnych doklejanych domyślnie przez SDK 4.x.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        });
}
