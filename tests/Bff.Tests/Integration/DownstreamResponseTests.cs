using System.Net;
using System.Text;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;

namespace Bff.Tests.Integration;

/// <summary>
/// Odpowiedzi serwisu po nagłówkach (fix round 1): ciało, które utknęło, kończy się 504 <c>downstream.timeout</c>, a
/// zerwane — 503 <c>downstream.unavailable</c> (M1); 401 serwisu przekazuje <c>WWW-Authenticate</c> (M2); 503 serwisu
/// z <c>Retry-After</c> nie otwiera wyłącznika i nie jest ponawiany (M6).
/// </summary>
[Collection("bff")]
public class DownstreamResponseTests(BffAppFixture fixture)
{
    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly (string, string)[] ShortTimeouts =
    [
        ("Downstream:Materials:Resilience:AttemptTimeout:Timeout", "00:00:00.200"),
        ("Downstream:Materials:Resilience:TotalRequestTimeout:Timeout", "00:00:01"),
    ];

    /// <summary>Odpowiedź 200, której ciało po kilku bajtach przestaje płynąć albo się zrywa.</summary>
    private static StubDownstream HeadersThen(Func<Stream> body)
        => new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(body()) { Headers = { { "Content-Type", "application/json" } } },
        }));

    public static TheoryData<string> Urls => [BffRoutes.Contents, $"{BffRoutes.Contents}/sen", BffRoutes.Favorites];

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task A_service_that_sends_headers_and_stalls_is_504_downstream_timeout(string url)
    {
        var stub = HeadersThen(() => new FailingBodyStream(stall: true));
        await using var host = fixture.MentalWith(() => stub, ShortTimeouts);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var started = DateTime.UtcNow;
        var response = await client.GetAsync(url, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.GatewayTimeout, "downstream.timeout");
        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_stalled_body_of_a_post_is_504_too()
    {
        var stub = HeadersThen(() => new FailingBodyStream(stall: true));
        await using var host = fixture.MentalWith(() => stub, ShortTimeouts);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.PostAsync(BffRoutes.Events, new StringContent("{\"events\":[]}", Encoding.UTF8, "application/json"), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.GatewayTimeout, "downstream.timeout");
        stub.Calls.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task A_body_that_breaks_off_is_503_downstream_unavailable(string url)
    {
        var stub = HeadersThen(() => new FailingBodyStream(stall: false));
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, BffRoutes.Favorites)]
    [InlineData(HttpStatusCode.NotModified, BffRoutes.Favorites)]
    [InlineData(HttpStatusCode.NoContent, BffRoutes.Contents + "/sen")]
    public async Task A_bodiless_service_response_passes_through_without_content_length(HttpStatusCode status, string url)
    {
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(status)));
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.GetAsync(url, Ct);

        response.StatusCode.Should().Be(status);
        response.Content.Headers.Contains("Content-Length").Should().BeFalse();
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task Www_authenticate_of_a_service_401_passes_through()
    {
        const string challenge = "Bearer realm=\"materials\", error=\"invalid_token\"";
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("""{"status":401,"code":"unauthorized"}""", Encoding.UTF8, "application/problem+json"),
            Headers = { { "WWW-Authenticate", challenge } },
        }));
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.GetAsync(BffRoutes.Contents, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        response.Headers.WwwAuthenticate.ToString().Should().Be(challenge);
    }

    [Fact]
    public async Task The_real_service_401_challenge_reaches_the_client()
    {
        using var bffOnly = BffAppFixture.CreateClient(fixture.Mental, BffTokens.For(Reader, BffTokens.MentalAudience));

        var response = await bffOnly.GetAsync(BffRoutes.Contents, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        response.Headers.WwwAuthenticate.Should().ContainSingle().Which.Scheme.Should().Be("Bearer");
    }

    [Fact]
    public async Task A_burst_of_service_503_with_retry_after_neither_retries_nor_opens_the_circuit_for_other_endpoints()
    {
        var stub = new StubDownstream((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.StartsWith("/v1/catalog/search", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("""{"status":503,"code":"search_unavailable"}""", Encoding.UTF8, "application/problem+json"),
                Headers = { { "Retry-After", "5" } },
            }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"items":[]}""", Encoding.UTF8, "application/json") }));
        // Wyłącznik od 10 wywołań (domyślnie 100) — ta sama proporcja awarii, krótszy test; regresja nie trwa minut.
        await using var host = fixture.MentalWith(() => stub, ("Downstream:Materials:Resilience:CircuitBreaker:MinimumThroughput", "10"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        // 30 odpowiedzi search_unavailable to 100% "błędów" serwisu.
        for (var i = 0; i < 30; i++)
        {
            var search = await client.GetAsync($"{BffRoutes.Search}?q=sen", Ct);
            await search.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
            search.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(5));
        }

        stub.Calls.Should().Be(30, "503 z Retry-After to odpowiedź serwisu dla klienta — BFF jej nie ponawia");
        (await client.GetAsync(BffRoutes.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "wyłącznik pozostał zamknięty");
    }

    [Fact]
    public async Task Genuine_transport_failures_still_open_the_circuit()
    {
        var stub = new StubDownstream((_, _) => throw new HttpRequestException("Odmowa połączenia."));
        await using var host = fixture.MentalWith(() => stub,
            ("Downstream:Materials:Resilience:Retry:MaxRetryAttempts", "1"),
            ("Downstream:Materials:Resilience:CircuitBreaker:MinimumThroughput", "10"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        for (var i = 0; i < 15; i++)
            await (await client.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");

        stub.Calls.Should().BeLessThan(30, "otwarty wyłącznik odcina dalsze wywołania serwisu");
    }

    /// <summary>Ciało odpowiedzi: dwa bajty, potem bez końca nic (stall) albo zerwanie połączenia.</summary>
    private sealed class FailingBodyStream(bool stall) : Stream
    {
        private bool _sentPrefix;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sentPrefix)
            {
                _sentPrefix = true;
                "{\""u8.CopyTo(buffer.Span);
                return 2;
            }

            if (!stall)
                throw new IOException("Połączenie zerwane w trakcie ciała.");

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
