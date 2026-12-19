using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Media.Application.Ports;
using Media.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace Media.Infrastructure.Vimeo;

internal sealed partial class VimeoVideoPlatform(
    IHttpClientFactory clients, IOptions<VimeoOptions> options, IMemoryCache cache, TimeProvider clock, ILogger<VimeoVideoPlatform> logger) : IVideoPlatform
{
    private const string ApiVersion = "application/vnd.vimeo.*+json;version=3.4";

    private const string HlsContentType = "application/vnd.apple.mpegurl";

    private const int TitleMaxLength = 128;

    private const int PartSizeBytes = 8 * 1024 * 1024;

    private static readonly TimeSpan UnreachableDelay = TimeSpan.FromMinutes(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly VimeoOptions _options = options.Value;

    // Vimeo counts the calls of the whole account; after a 429 nobody asks before this time.
    private long _busyUntilTicks;

    public bool Enabled => !string.IsNullOrWhiteSpace(_options.AccessToken);

    public async Task<VideoUpload> CreateAsync(MediaCode code, string title, long sizeBytes, CancellationToken ct)
    {
        var body = new
        {
            Name = title.Length > TitleMaxLength ? title[..TitleMaxLength] : title,
            Description = $"materials-media: {code.Value}",
            Upload = new { Approach = "tus", Size = sizeBytes },
            Privacy = new { View = _options.PrivacyView, Embed = _options.PrivacyEmbed },
        };
        using var answer = await SendAsync(HttpMethod.Post, "me/videos?fields=uri,upload.upload_link", body, ct);
        var video = await ReadAsync<CreatedVideo>(answer, ct);
        return new VideoUpload(video.Uri[(video.Uri.LastIndexOf('/') + 1)..], video.Upload.UploadLink);
    }

    // One part is held in memory, so what the server did not confirm is sent again without rewinding the stream.
    public async Task UploadAsync(Uri uploadUrl, Stream content, long sizeBytes, CancellationToken ct)
    {
        var http = clients.CreateClient(VimeoModule.UploadClient);
        var part = new byte[Math.Min(PartSizeBytes, sizeBytes)];
        var held = 0;
        for (long offset = 0; offset < sizeBytes;)
        {
            held += await content.ReadAtLeastAsync(part.AsMemory(held), part.Length - held, throwOnEndOfStream: false, ct);
            if (held == 0) throw new IOException($"Plik skończył się po {offset} z {sizeBytes} bajtów.");

            var confirmed = await SendPartAsync(http, uploadUrl, offset, part.AsMemory(0, held), ct);
            var accepted = confirmed - offset;
            if (accepted <= 0 || accepted > held) throw new IOException($"Vimeo potwierdziło {confirmed} bajtów po wysłaniu {offset + held}.");

            part.AsSpan((int)accepted, held - (int)accepted).CopyTo(part);
            held -= (int)accepted;
            offset = confirmed;
        }
    }

    public async Task<VideoStatus> GetStatusAsync(string videoId, CancellationToken ct)
    {
        using var answer = await SendAsync(HttpMethod.Get, $"videos/{videoId}?fields=upload.status,transcode.status", null, ct);
        if (answer.StatusCode == HttpStatusCode.NotFound) return VideoStatus.Missing;
        var video = await ReadAsync<VideoProgress>(answer, ct);
        return (video.Upload?.Status, video.Transcode?.Status) switch
        {
            ("error", _) or (_, "error") => VideoStatus.Failed,
            ("in_progress", _) => VideoStatus.Uploading,
            (_, "complete") => VideoStatus.Ready,
            _ => VideoStatus.Processing,
        };
    }

    public async Task<VideoLink?> GetLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct)
    {
        var key = (typeof(VideoLink), videoId, kind);
        if (cache.TryGetValue(key, out CachedLink? cached) && cached!.FreshUntil > clock.GetUtcNow()) return cached.Link;

        VideoLink? link;
        try
        {
            link = await AskForLinkAsync(videoId, kind, ct);
        }
        catch (Exception e) when (e is VideoPlatformBusyException or HttpRequestException)
        {
            LogNoLink(logger, videoId, e.Message);
            return null;
        }

        if (link is null)
        {
            LogNoLink(logger, videoId, "Vimeo nie podało adresu z czasem ważności");
            return null;
        }

        var now = clock.GetUtcNow();
        var reuse = (link.ExpiresAt - now) * _options.LinkCacheFraction;
        if (reuse > TimeSpan.Zero) cache.Set(key, new CachedLink(link, now + reuse), reuse);
        return link;
    }

    public async Task DeleteAsync(string videoId, CancellationToken ct)
    {
        using var answer = await SendAsync(HttpMethod.Delete, $"videos/{videoId}", null, ct);
        if (answer.StatusCode != HttpStatusCode.NotFound) answer.EnsureSuccessStatusCode();
    }

    private async Task<VideoLink?> AskForLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct)
    {
        var fields = kind == VideoLinkKind.Stream ? "play.hls" : "play.progressive";
        using var answer = await SendAsync(HttpMethod.Get, $"videos/{videoId}?fields={fields}", null, ct);
        if (answer.StatusCode == HttpStatusCode.NotFound) return null;
        var play = (await ReadAsync<PlayableVideo>(answer, ct)).Play;
        if (kind == VideoLinkKind.Stream)
            return play?.Hls is { Link: { } hls, LinkExpirationTime: { } hlsExpires } ? new VideoLink(hls, HlsContentType, null, hlsExpires) : null;

        var files = (play?.Progressive ?? []).Where(f => f is { Link: not null, LinkExpirationTime: not null })
            .OrderBy(f => f.ShorterSide).ThenBy(f => f.Size).ToList();
        var file = kind == VideoLinkKind.File ? files.LastOrDefault(f => f.ShorterSide <= _options.DownloadMaxHeight) ?? files.FirstOrDefault() : files.FirstOrDefault();
        return file is null ? null : new VideoLink(file.Link!, file.Type ?? "video/mp4", file.Size, file.LinkExpirationTime!.Value);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string address, object? body, CancellationToken ct)
    {
        var busyUntil = new DateTimeOffset(Interlocked.Read(ref _busyUntilTicks), TimeSpan.Zero);
        if (busyUntil > clock.GetUtcNow()) throw new VideoPlatformBusyException(busyUntil);

        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(ApiVersion));
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", _options.AccessToken);
        if (body is not null) request.Content = new StringContent(JsonSerializer.Serialize(body, Json), Encoding.UTF8, "application/json");
        var answer = await ReachAsync(() => clients.CreateClient(VimeoModule.ApiClient).SendAsync(request, ct));
        if (answer.StatusCode != HttpStatusCode.TooManyRequests) return answer;

        var retryAt = ResetOf(answer);
        answer.Dispose();
        Interlocked.Exchange(ref _busyUntilTicks, retryAt.UtcTicks);
        throw new VideoPlatformBusyException(retryAt);
    }

    private async Task<long> SendPartAsync(HttpClient http, Uri uploadUrl, long offset, ReadOnlyMemory<byte> part, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, uploadUrl) { Content = new ReadOnlyMemoryContent(part) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/offset+octet-stream");
        request.Headers.Add("Tus-Resumable", "1.0.0");
        request.Headers.Add("Upload-Offset", offset.ToString(CultureInfo.InvariantCulture));
        using var answer = await ReachAsync(() => http.SendAsync(request, ct));
        answer.EnsureSuccessStatusCode();
        return answer.Headers.TryGetValues("Upload-Offset", out var values) && long.TryParse(values.First(), CultureInfo.InvariantCulture, out var confirmed)
            ? confirmed
            : throw new IOException("Vimeo nie potwierdziło, ile bajtów przyjęło.");
    }

    // No connection, a timeout, an open circuit and a 5xx all mean "come back later"; a refusal (4xx) is the caller's to handle.
    private async Task<HttpResponseMessage> ReachAsync(Func<Task<HttpResponseMessage>> send)
    {
        HttpResponseMessage answer;
        try
        {
            answer = await send();
        }
        catch (Exception e) when (e is HttpRequestException or ExecutionRejectedException)
        {
            throw new VideoPlatformBusyException(clock.GetUtcNow() + UnreachableDelay, e);
        }

        if (answer.StatusCode < HttpStatusCode.InternalServerError) return answer;
        var status = (int)answer.StatusCode;
        answer.Dispose();
        throw new VideoPlatformBusyException(clock.GetUtcNow() + UnreachableDelay, new HttpRequestException($"Vimeo odpowiedziało {status}."));
    }

    private DateTimeOffset ResetOf(HttpResponseMessage answer)
        => answer.Headers.TryGetValues("X-RateLimit-Reset", out var values)
            && DateTimeOffset.TryParse(values.First(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var reset)
            ? reset.ToUniversalTime()
            : clock.GetUtcNow() + UnreachableDelay;

    private static async Task<T> ReadAsync<T>(HttpResponseMessage answer, CancellationToken ct)
    {
        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadFromJsonAsync<T>(Json, ct) ?? throw new HttpRequestException("Vimeo odpowiedziało pustym dokumentem.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Brak adresu filmu {VideoId}: {Reason}")]
    private static partial void LogNoLink(ILogger logger, string videoId, string reason);

    private sealed record CachedLink(VideoLink Link, DateTimeOffset FreshUntil);

    private sealed record CreatedVideo(string Uri, CreatedUpload Upload);

    private sealed record CreatedUpload(Uri UploadLink);

    private sealed record VideoProgress(StatusField? Upload, StatusField? Transcode);

    private sealed record StatusField(string? Status);

    private sealed record PlayableVideo(PlayLinks? Play);

    private sealed record PlayLinks(HlsLink? Hls, IReadOnlyList<FileLink>? Progressive);

    private sealed record HlsLink(Uri? Link, DateTimeOffset? LinkExpirationTime);

    private sealed record FileLink(string? Type, int Width, int Height, long? Size, Uri? Link, DateTimeOffset? LinkExpirationTime)
    {
        public int ShorterSide => Math.Min(Width, Height);
    }
}
