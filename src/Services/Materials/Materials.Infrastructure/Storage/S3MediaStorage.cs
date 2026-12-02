using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Materials.Application.BuildingBlocks.Time;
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

    /// <summary>Retries after the first attempt (standard mode: three attempts in total).</summary>
    private const int MaxErrorRetry = 2;

    /// <summary>Per HTTP attempt; generous because a media upload streams the whole file in one request.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    private readonly AmazonS3Client _client;
    private readonly AmazonS3Client _publicClient;
    private readonly Protocol _publicProtocol;
    private static readonly TimeSpan MaxValidity = TimeSpan.FromDays(7);

    private readonly IClock _clock;
    private readonly string _bucket;

    public S3MediaStorage(IOptions<S3StorageOptions> options, IClock clock)
    {
        var value = options.Value;
        _clock = clock;
        _bucket = value.Bucket;
        _client = CreateClient(value, value.ServiceUrl);
        var publicEndpoint = string.IsNullOrWhiteSpace(value.PublicEndpoint) ? value.ServiceUrl : value.PublicEndpoint;
        _publicClient = CreateClient(value, publicEndpoint);
        // Adres podpisany domyślnie dostaje https; ma mieć schemat adresu publicznego.
        _publicProtocol = new Uri(publicEndpoint).Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;
    }

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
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
            Expires = _clock.UtcNow.UtcDateTime.Add(validFor)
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

    public void Dispose()
    {
        _client.Dispose();
        _publicClient.Dispose();
    }

    private static AmazonS3Client CreateClient(S3StorageOptions options, string serviceUrl)
        => new(new BasicAWSCredentials(options.AccessKey, options.SecretKey), new AmazonS3Config
        {
            ServiceURL = serviceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = SigningRegion,
            // SeaweedFS nie obsługuje sum kontrolnych doklejanych domyślnie przez SDK 4.x.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            // The SDK's own retry (jittered backoff, retry quota) instead of Polly on top; stated, not left to SDK defaults.
            RetryMode = RequestRetryMode.Standard,
            MaxErrorRetry = MaxErrorRetry,
            Timeout = RequestTimeout,
        });
}
