using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bff.Tests.Reader;

/// <summary>The files of a DFS share reach the reader through the BFF: the share and the service are not reachable from outside.</summary>
public class MediaContentTests
{
    private const string Address = "/v1/media/content/materials/M/sen-C.mp3?purpose=view&expires=9&signature=a-b_c";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_content_goes_through_with_its_range()
    {
        HttpRequestHeaders? asked = null;
        var stub = new StubDownstream((request, _) =>
        {
            asked = request.Headers;
            var part = StubDownstream.Response(HttpStatusCode.PartialContent, "23", "audio/mpeg");
            part.Content.Headers.ContentRange = new ContentRangeHeaderValue(2, 3, 10);
            part.Content.Headers.LastModified = DateTimeOffset.UnixEpoch;
            part.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "sen-C.mp3" };
            part.Headers.AcceptRanges.Add("bytes");
            part.Headers.ETag = new EntityTagHeaderValue("\"e\"");
            part.Headers.TryAddWithoutValidation("Cache-Control", "private, max-age=60");
            part.Headers.TryAddWithoutValidation("Content-Security-Policy", "sandbox; default-src 'none'");
            part.Headers.TryAddWithoutValidation("X-Content-Type-Options", "nosniff");
            part.Headers.TryAddWithoutValidation("X-Internal", "media-7c9f");
            return Task.FromResult(part);
        });
        await using var bff = new BffHost(stub);
        using var request = new HttpRequestMessage(HttpMethod.Get, Address) { Headers = { Range = new RangeHeaderValue(2, 3) } };
        request.Headers.TryAddWithoutValidation("If-Range", "\"e\"");

        using var response = await bff.ClientWithToken(null).SendAsync(request, Ct);

        stub.Last.Uri.ToString().Should().Be("http://media.test" + Address);
        asked!.Range!.ToString().Should().Be("bytes=2-3");
        asked.IfRange!.ToString().Should().Be("\"e\"");
        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("23");
        response.Content.Headers.ContentRange!.ToString().Should().Be("bytes 2-3/10");
        response.Content.Headers.ContentType!.MediaType.Should().Be("audio/mpeg");
        response.Content.Headers.ContentLength.Should().Be(2);
        response.Content.Headers.LastModified.Should().Be(DateTimeOffset.UnixEpoch);
        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        response.Headers.AcceptRanges.Should().Equal("bytes");
        response.Headers.ETag!.Tag.Should().Be("\"e\"");
        response.Headers.CacheControl!.MaxAge.Should().Be(TimeSpan.FromSeconds(60));
        response.Headers.GetValues("Content-Security-Policy").Should().Equal("sandbox; default-src 'none'");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.Contains("X-Internal").Should().BeFalse();
    }

    [Fact]
    public async Task The_content_needs_no_token_and_passes_none_on()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "x", "audio/mpeg");
        await using var bff = new BffHost(stub);

        (await bff.ClientWithToken(null).GetAsync(Address, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await bff.Client().GetAsync(Address, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        stub.Requests.Should().OnlyContain(r => r.Authorization == null);
    }

    [Fact]
    public async Task Head_is_asked_as_head()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "", "audio/mpeg");
        await using var bff = new BffHost(stub);
        using var request = new HttpRequestMessage(HttpMethod.Head, Address);

        (await bff.ClientWithToken(null).SendAsync(request, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        stub.Last.Method.Should().Be(HttpMethod.Head);
    }

    [Fact]
    public async Task The_content_is_not_buffered()
    {
        var rest = new TaskCompletionSource();
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new HeldStream(rest.Task)) }));
        await using var bff = new BffHost(stub);

        using var response = await bff.ClientWithToken(null).GetAsync(Address, HttpCompletionOption.ResponseHeadersRead, Ct);
        await using var body = await response.Content.ReadAsStreamAsync(Ct);
        var first = await body.ReadAsync(new byte[10], Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Ct);

        first.Should().Be(1); // it came while the service still held the rest
        rest.SetResult();
        (await body.ReadAsync(new byte[10], Ct)).Should().Be(1);
    }

    [Fact]
    public async Task A_client_that_leaves_cancels_the_call_to_the_registry()
    {
        var asked = new TaskCompletionSource();
        var cancelled = new TaskCompletionSource();
        var stub = new StubDownstream(async (_, token) =>
        {
            token.Register(() => cancelled.TrySetResult());
            asked.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("nieosiągalne");
        });
        var log = new ErrorLog();
        await using var host = new BffHost(stub);
        await using var bff = host.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log)));
        using var left = new CancellationTokenSource();

        var call = bff.CreateClient().GetAsync(Address, left.Token);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await left.CancelAsync();

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        await FluentActions.Awaiting(() => call).Should().ThrowAsync<OperationCanceledException>();
        log.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.RequestedRangeNotSatisfiable)]
    public async Task A_refusal_of_the_registry_passes_unchanged(HttpStatusCode status)
    {
        var stub = StubDownstream.Json(status, """{"code":"odmowa"}""", "application/problem+json");
        await using var bff = new BffHost(stub);

        using var response = await bff.ClientWithToken(null).GetAsync(Address, Ct);

        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("""{"code":"odmowa"}""");
        stub.Calls.Should().Be(1);
    }

    [Fact]
    public async Task An_unreachable_registry_is_503()
    {
        await using var bff = new BffHost(new StubDownstream((_, _) => throw new HttpRequestException("brak połączenia")));

        (await bff.ClientWithToken(null).GetAsync(Address, Ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    // Gives one byte, holds the next one until it is released, then ends.
    private sealed class HeldStream(Task released) : MemoryStream
    {
        private int _reads;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_reads == 2) return 0;
            if (_reads++ == 1) await released.WaitAsync(cancellationToken);
            buffer.Span[0] = 1;
            return 1;
        }

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            var buffer = new byte[1];
            while (await ReadAsync(buffer, cancellationToken) > 0) await destination.WriteAsync(buffer, cancellationToken);
        }
    }

    private sealed class ErrorLog : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Errors { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose() { }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Errors.Enqueue(formatter(state, exception));
        }
    }
}
