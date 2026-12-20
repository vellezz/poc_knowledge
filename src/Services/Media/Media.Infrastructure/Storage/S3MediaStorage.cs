using Media.Application.Ports;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Storage;

public sealed class S3MediaStorage : IMediaStorage, IStorageProbe, IDisposable
{
    private const string SigningRegion = "us-east-1";

    private const int MaxErrorRetry = 2;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    private const long PartSizeBytes = 8 * 1024 * 1024;

    private readonly AmazonS3Client _client;
    private readonly TransferUtility _transfer;
    private readonly AmazonS3Client _publicClient;
    private readonly Protocol _publicProtocol;
    private readonly Protocol _protocol;
    private static readonly TimeSpan MaxValidity = TimeSpan.FromDays(7);

    private readonly TimeProvider _clock;
    private readonly string _bucket;

    public S3MediaStorage(IOptions<S3StorageOptions> options, TimeProvider clock)
    {
        var value = options.Value;
        _clock = clock;
        _bucket = value.Bucket;
        _client = CreateClient(value, value.ServiceUrl);
        _transfer = new TransferUtility(_client);
        var publicEndpoint = string.IsNullOrWhiteSpace(value.PublicEndpoint) ? value.ServiceUrl : value.PublicEndpoint;
        _publicClient = CreateClient(value, publicEndpoint);
        _publicProtocol = ProtocolOf(publicEndpoint);
        _protocol = ProtocolOf(value.ServiceUrl);
    }

    // The request body cannot be rewound and its length is unknown, so the SDK sends it as a multipart upload, holding
    // one part in memory at a time (nothing on disk); a failed read aborts the upload.
    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await _transfer.UploadAsync(new TransferUtilityUploadRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            PartSize = PartSizeBytes,
            AutoCloseStream = false,
        }, ct);
    }

    public async Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
        => new(await SignAsync(_publicClient, _publicProtocol, key, validFor, purpose));

    public async Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct)
        => await SignAsync(_client, _protocol, key, validFor, UrlPurpose.View);

    public async Task<StoredObject> OpenReadAsync(string key, CancellationToken ct)
    {
        var stored = await _client.GetObjectAsync(_bucket, key, ct);
        return new StoredObject(stored.ResponseStream, stored.ContentLength);
    }

    private async Task<string> SignAsync(AmazonS3Client client, Protocol protocol, string key, TimeSpan validFor, UrlPurpose purpose)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validFor, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(validFor, MaxValidity);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Protocol = protocol,
            Expires = _clock.GetUtcNow().UtcDateTime.Add(validFor)
        };
        if (purpose == UrlPurpose.Download || Media.Domain.MediaKey.RunsScripts(key)) request.ResponseHeaderOverrides.ContentDisposition = "attachment";
        return await client.GetPreSignedURLAsync(request);
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
        => await _client.DeleteObjectAsync(_bucket, key, ct);

    public async Task ProbeAsync(CancellationToken ct)
        => await _client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _bucket, MaxKeys = 1 }, ct);

    public void Dispose()
    {
        _transfer.Dispose();
        _client.Dispose();
        _publicClient.Dispose();
    }

    private static Protocol ProtocolOf(string address) => new Uri(address).Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;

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
