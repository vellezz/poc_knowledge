using System.Net;
using System.Text;
using System.Text.Json;
using Media.Application;
using Media.Application.Ports;
using Media.Domain;
using Media.Infrastructure.Vimeo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Media.IntegrationTests.Vimeo;

public sealed class VimeoVideoPlatformTests : IDisposable
{
    private const string UploadAddress = "https://tus.vimeo.test/files/abc?token=t";

    private readonly Clock _clock = new();
    private readonly List<Call> _calls = [];
    private Func<Call, HttpResponseMessage> _answer = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
    private ServiceProvider? _services;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _services?.Dispose();

    [Fact]
    public async Task Create_declares_the_size_the_tus_approach_and_the_privacy()
    {
        _answer = _ => Json("""{"uri":"/videos/123","upload":{"upload_link":"https://tus.vimeo.test/files/abc?token=t"}}""", HttpStatusCode.Created);

        var code = MediaCode.New();
        var created = await Platform().CreateAsync(code, "Sen głęboki.mp4", 5000, Ct);

        created.Should().Be(new VideoUpload("123", new Uri(UploadAddress)));
        var call = _calls.Single();
        call.Method.Should().Be(HttpMethod.Post);
        call.Uri.AbsolutePath.Should().Be("/me/videos");
        call.Uri.Query.Should().Contain("fields=");
        call.Accept.Should().Be("application/vnd.vimeo.*+json; version=3.4");
        call.Authorization.Should().Be("bearer token-vimeo");
        var body = JsonDocument.Parse(call.Body).RootElement;
        body.GetProperty("name").GetString().Should().Be("Sen głęboki.mp4");
        body.GetProperty("description").GetString().Should().Be($"materials-media: {code.Value}");
        body.GetProperty("upload").GetProperty("approach").GetString().Should().Be("tus");
        body.GetProperty("upload").GetProperty("size").GetInt64().Should().Be(5000);
        body.GetProperty("privacy").GetProperty("view").GetString().Should().Be("nobody");
        body.GetProperty("privacy").GetProperty("embed").GetString().Should().Be("private");
    }

    [Fact]
    public async Task Upload_continues_from_the_offset_the_server_confirms()
    {
        var confirmed = new Queue<long>([4, 10]);
        _answer = _ => Offset(confirmed.Dequeue());

        await Platform().UploadAsync(new Uri(UploadAddress), new MemoryStream("0123456789"u8.ToArray()), 10, Ct);

        _calls.Select(c => (c.Method.Method, c.UploadOffset, Encoding.UTF8.GetString(c.Body)))
            .Should().Equal(("PATCH", "0", "0123456789"), ("PATCH", "4", "456789"));
        _calls.Should().OnlyContain(c => c.Uri == new Uri(UploadAddress) && c.TusResumable == "1.0.0" && c.ContentType == "application/offset+octet-stream");
    }

    [Fact]
    public async Task Upload_sends_a_large_file_in_parts_of_8_MB()
    {
        const int size = 20 * 1024 * 1024;
        _answer = call => Offset(long.Parse(call.UploadOffset!) + call.Body.Length);

        await Platform().UploadAsync(new Uri(UploadAddress), new MemoryStream(new byte[size]), size, Ct);

        _calls.Select(c => c.Body.Length).Should().Equal(8 * 1024 * 1024, 8 * 1024 * 1024, 4 * 1024 * 1024);
    }

    [Fact]
    public async Task An_upload_that_makes_no_progress_or_ends_too_early_fails()
    {
        _answer = _ => Offset(0);
        await FluentActions.Awaiting(() => Platform().UploadAsync(new Uri(UploadAddress), new MemoryStream(new byte[10]), 10, Ct)).Should().ThrowAsync<IOException>();

        _answer = call => Offset(long.Parse(call.UploadOffset!) + call.Body.Length);
        await FluentActions.Awaiting(() => Platform().UploadAsync(new Uri(UploadAddress), new MemoryStream(new byte[5]), 10, Ct)).Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task Upload_does_not_send_the_token_to_the_upload_address()
    {
        _answer = _ => Offset(1);

        await Platform().UploadAsync(new Uri(UploadAddress), new MemoryStream([1]), 1, Ct);

        _calls.Single().Authorization.Should().BeNull();
    }

    [Theory]
    [InlineData("in_progress", "in_progress", VideoStatus.Uploading)]
    [InlineData("complete", "in_progress", VideoStatus.Processing)]
    [InlineData("complete", "complete", VideoStatus.Ready)]
    [InlineData("complete", "error", VideoStatus.Failed)]
    [InlineData("error", "in_progress", VideoStatus.Failed)]
    public async Task Status_maps_the_answer(string upload, string transcode, VideoStatus expected)
    {
        _answer = _ => Json($$$"""{"upload":{"status":"{{{upload}}}"},"transcode":{"status":"{{{transcode}}}"}}""");

        (await Platform().GetStatusAsync("123", Ct)).Should().Be(expected);

        _calls.Single().Uri.AbsolutePath.Should().Be("/videos/123");
    }

    [Fact]
    public async Task A_video_vimeo_does_not_know_is_missing_and_deleting_it_is_not_an_error()
    {
        (await Platform().GetStatusAsync("123", Ct)).Should().Be(VideoStatus.Missing);
        await Platform().Invoking(p => p.DeleteAsync("123", Ct)).Should().NotThrowAsync();

        _calls.Last().Method.Should().Be(HttpMethod.Delete);
    }

    [Fact]
    public async Task Stream_link_is_hls_with_its_expiry()
    {
        _answer = _ => Play();

        var link = await Platform().GetLinkAsync("123", VideoLinkKind.Stream, Ct);

        link.Should().Be(new VideoLink(new Uri("https://cdn.test/hls.m3u8"), "application/vnd.apple.mpegurl", null, Clock.Start.AddHours(1)));
    }

    [Theory]
    [InlineData(720, "https://cdn.test/720.mp4", 700)] // a vertical film: its shorter side counts
    [InlineData(1080, "https://cdn.test/1080.mp4", 1080)]
    [InlineData(100, "https://cdn.test/240.mp4", 240)] // all are larger, so the smallest
    public async Task A_file_link_is_the_best_not_above_DownloadMaxHeight(int maxHeight, string url, long size)
    {
        _answer = _ => Play();

        var link = await Platform(("Vimeo:DownloadMaxHeight", $"{maxHeight}")).GetLinkAsync("123", VideoLinkKind.File, Ct);

        link.Should().Be(new VideoLink(new Uri(url), "video/mp4", size, Clock.Start.AddHours(2)));
    }

    [Fact]
    public async Task The_smallest_file_link_is_the_lowest_rendition()
    {
        _answer = _ => Play();

        (await Platform().GetLinkAsync("123", VideoLinkKind.SmallestFile, Ct))!.Url.Should().Be(new Uri("https://cdn.test/240.mp4"));
    }

    [Fact]
    public async Task A_video_without_links_gives_none()
    {
        _answer = _ => Json("""{"play":{"status":"unavailable"}}""");

        (await Platform().GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().BeNull();
        (await Platform().GetLinkAsync("123", VideoLinkKind.File, Ct)).Should().BeNull();
    }

    [Fact]
    public async Task A_link_is_reused_for_the_configured_part_of_its_life()
    {
        _answer = _ => Play();
        var platform = Platform();

        await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct);
        _clock.Now = Clock.Start.AddMinutes(29);
        await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct);
        _calls.Should().HaveCount(1);

        _clock.Now = Clock.Start.AddMinutes(31);
        await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct);
        _calls.Should().HaveCount(2);
    }

    [Fact]
    public async Task After_429_no_call_is_made_until_the_reset()
    {
        _answer = _ => Play();
        var platform = Platform();
        await platform.GetLinkAsync("znany", VideoLinkKind.Stream, Ct);
        _answer = _ =>
        {
            var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            busy.Headers.Add("X-RateLimit-Reset", Clock.Start.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm:sszzz"));
            return busy;
        };
        _calls.Clear();

        (await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().BeNull();
        (await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().BeNull();
        (await platform.Invoking(p => p.GetStatusAsync("123", Ct)).Should().ThrowAsync<VideoPlatformBusyException>())
            .Which.RetryAt.Should().Be(Clock.Start.AddMinutes(1));
        (await platform.GetLinkAsync("znany", VideoLinkKind.Stream, Ct)).Should().NotBeNull();
        _calls.Should().HaveCount(1);

        _clock.Now = Clock.Start.AddMinutes(1);
        _answer = _ => Play();
        (await platform.GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().NotBeNull();
    }

    [Fact]
    public async Task A_link_of_an_unreachable_platform_is_null()
    {
        _answer = _ => throw new HttpRequestException("brak połączenia");

        (await Platform().GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().BeNull();
        await Platform().Invoking(p => p.GetStatusAsync("123", Ct)).Should().ThrowAsync<VideoPlatformBusyException>();
    }

    [Fact]
    public async Task A_refused_token_is_an_error_and_not_a_busy_platform()
    {
        _answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await Platform().Invoking(p => p.GetStatusAsync("123", Ct)).Should().ThrowAsync<HttpRequestException>();
        (await Platform().GetLinkAsync("123", VideoLinkKind.Stream, Ct)).Should().BeNull();
    }

    [Fact]
    public async Task Creating_a_video_is_never_repeated()
    {
        _answer = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        await Platform().Invoking(p => p.CreateAsync(MediaCode.New(), "a", 1, Ct)).Should().ThrowAsync<VideoPlatformBusyException>();

        _calls.Should().HaveCount(1);
    }

    [Fact]
    public void Without_a_token_it_is_disabled()
    {
        Platform().Enabled.Should().BeTrue();
        Platform(("Vimeo:AccessToken", "")).Enabled.Should().BeFalse();
    }

    [Fact]
    public void Vimeo_audio_without_a_token_stops_the_start()
    {
        var services = Services(("Vimeo:AccessToken", ""), ("Audio:Provider", "Vimeo"));

        services.Invoking(s => s.GetRequiredService<IOptions<VimeoOptions>>().Value).Should().Throw<OptionsValidationException>().WithMessage("*Vimeo:AccessToken*");
    }

    [Theory]
    [InlineData("Vimeo:LinkCacheFraction", "1.5")]
    [InlineData("Vimeo:MaxVideoBytes", "0")]
    [InlineData("Vimeo:AbandonedUploadAfter", "00:00:00")]
    [InlineData("Vimeo:BaseAddress", "ftp://api")]
    public void A_setting_out_of_range_stops_the_start(string key, string value)
    {
        Services((key, value)).Invoking(s => s.GetRequiredService<IOptions<VimeoOptions>>().Value).Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void The_settings_reach_the_use_cases()
    {
        Services(("Audio:Provider", "Vimeo"), ("Vimeo:MaxVideoBytes", "77")).GetRequiredService<MediaSettings>()
            .Should().Be(new MediaSettings(AudioProvider.Vimeo, 77));
        Services().GetRequiredService<MediaSettings>().Should().Be(new MediaSettings(AudioProvider.Storage, 5368709120));
    }

    private IVideoPlatform Platform(params (string Key, string Value)[] settings) => Services(settings).GetRequiredService<IVideoPlatform>();

    private ServiceProvider Services(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["Vimeo:AccessToken"] = "token-vimeo", ["Vimeo:Resilience:Retry:Delay"] = "00:00:00.001" };
        foreach (var (key, value) in settings) values[key] = value;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddVimeo(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        foreach (var client in new[] { VimeoModule.ApiClient, VimeoModule.UploadClient })
            services.AddHttpClient(client).ConfigurePrimaryHttpMessageHandler(() => new Stub(this));
        _services?.Dispose();
        return _services = services.BuildServiceProvider();
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/vnd.vimeo.video+json") };

    private static HttpResponseMessage Offset(long offset) => new(HttpStatusCode.NoContent) { Headers = { { "Upload-Offset", $"{offset}" } } };

    private static HttpResponseMessage Play() => Json(
        """
        {"play":{"status":"playable",
          "hls":{"link":"https://cdn.test/hls.m3u8","link_expiration_time":"2026-12-19T11:00:00+00:00"},
          "progressive":[
            {"type":"video/mp4","width":1080,"height":1920,"size":1080,"link":"https://cdn.test/1080.mp4","link_expiration_time":"2026-12-19T12:00:00+00:00"},
            {"type":"video/mp4","width":240,"height":426,"size":240,"link":"https://cdn.test/240.mp4","link_expiration_time":"2026-12-19T12:00:00+00:00"},
            {"type":"video/mp4","width":720,"height":1280,"size":700,"link":"https://cdn.test/720.mp4","link_expiration_time":"2026-12-19T12:00:00+00:00"}]}}
        """);

    private sealed record Call(
        HttpMethod Method, Uri Uri, string? Authorization, string Accept, string? UploadOffset, string? TusResumable, string? ContentType, byte[] Body);

    private sealed class Stub(VimeoVideoPlatformTests test) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var call = new Call(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), request.Headers.Accept.ToString(),
                request.Headers.TryGetValues("Upload-Offset", out var offset) ? offset.Single() : null,
                request.Headers.TryGetValues("Tus-Resumable", out var tus) ? tus.Single() : null,
                request.Content?.Headers.ContentType?.ToString(),
                request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken));
            lock (test._calls) test._calls.Add(call);
            return test._answer(call);
        }
    }

    private sealed class Clock : TimeProvider
    {
        public static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

        public DateTimeOffset Now { get; set; } = Start;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
