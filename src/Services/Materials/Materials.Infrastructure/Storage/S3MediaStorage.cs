using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Storage;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Storage;

public sealed class S3MediaStorage : IMediaStorage, IDisposable
{
    private const string SigningRegion = "us-east-1";

    private const int MaxErrorRetry = 2;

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
        _publicProtocol = new Uri(publicEndpoint).Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;
    }

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await _client.PutObjectAsync(
            new PutObjectRequest { BucketName = _bucket, Key = key, InputStream = content, ContentType = contentType }, ct);
    }

    public async Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
    {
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
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            RetryMode = RequestRetryMode.Standard,
            MaxErrorRetry = MaxErrorRetry,
            Timeout = RequestTimeout,
        });
}
