using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Materials.Application.Storage;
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
    private static readonly TimeSpan MaxValidity = TimeSpan.FromDays(7);

    private readonly bool _createBucketIfMissing;
    private readonly string _bucket;
    private readonly SemaphoreSlim _bucketGate = new(1, 1);
    private bool _bucketReady;

    public S3MediaStorage(IOptions<S3StorageOptions> options)
    {
        var value = options.Value;
        _bucket = value.Bucket;
        _createBucketIfMissing = value.CreateBucketIfMissing;
        _client = CreateClient(value, value.ServiceUrl);
        var publicEndpoint = string.IsNullOrWhiteSpace(value.PublicEndpoint) ? value.ServiceUrl : value.PublicEndpoint;
        _publicClient = CreateClient(value, publicEndpoint);
        // Adres podpisany domyślnie dostaje https; ma mieć schemat adresu publicznego.
        _publicProtocol = new Uri(publicEndpoint).Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;
    }

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await CreateBucketIfConfiguredAsync(ct);
        await _client.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = key, InputStream = content, ContentType = contentType }, ct);
    }

    public async Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
    {
        // SigV4 pozwala na adresy ważne najwyżej 7 dni.
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validFor, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(validFor, MaxValidity);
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
        => await _client.DeleteObjectAsync(_bucket, key, ct);

    /// <summary>
    /// Sprawdzenie gotowości: prawdziwe zapytanie tylko do odczytu przy każdym wywołaniu; wyjątek, gdy magazyn nie odpowiada
    /// albo brakuje kubełka.
    /// </summary>
    internal async Task ProbeAsync(CancellationToken ct)
        => await _client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _bucket, MaxKeys = 1 }, ct);

    /// <summary>Tworzy kubełek, o ile włączono <see cref="S3StorageOptions.CreateBucketIfMissing"/>; inaczej nic nie robi.</summary>
    internal async Task CreateBucketIfConfiguredAsync(CancellationToken ct)
    {
        if (!_createBucketIfMissing || _bucketReady) return;
        await EnsureBucketAsync(ct);
    }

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
