using System.Net;
using System.Text;
using Bff.Experience.Shared.Controllers;
using Bff.Experience.Shared.Downstream;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;

namespace Bff.Tests.Integration;

/// <summary>
/// Reguły ponowień i wyłącznika oraz limit odpowiedzi (fix round 2): awaria spowodowana żądaniem klienta nie liczy się
/// do wyłącznika (N1); odpowiedź serwisu ponad limit buforowania → 502 <c>downstream.response_too_large</c> (N2);
/// wyjątek dla 503 dotyczy tylko problemów serwisu, nie dowolnego 503 z <c>Retry-After</c> (N3).
/// </summary>
[Collection("bff")]
public class ResilienceRulesTests(BffAppFixture fixture)
{
    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Wyłącznik czuły jak w produkcji co do proporcji, ale już od 10 wywołań — żeby test mieścił się w chwili.</summary>
    private static readonly (string, string) SensitiveBreaker = ("Downstream:Materials:Resilience:CircuitBreaker:MinimumThroughput", "10");

    private static HttpResponseMessage Ok() => new(HttpStatusCode.OK) { Content = new StringContent("""{"items":[]}""", Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Oversized_chunked_bodies_get_413_each_and_leave_the_circuit_closed()
    {
        var stub = new StubDownstream(async (request, ct) =>
        {
            try
            {
                if (request.Content is not null)
                    await request.Content.ReadAsByteArrayAsync(ct); // serwis czyta ciało — limit BFF-a przerywa przekazywanie
            }
            catch (Exception e) when (e is not HttpRequestException)
            {
                // Jak SocketsHttpHandler: błąd wysyłania ciała wychodzi jako HttpRequestException (dla wyłącznika "transient").
                throw new HttpRequestException("Error while copying content to a stream.", e);
            }

            return Ok();
        });
        // Prawdziwy Kestrel: serwer testowy w pamięci wylicza Content-Length, a tu ciało ma iść kawałkami (bez długości).
        await using var host = fixture.MentalWith(() => stub, SensitiveBreaker);
        host.UseKestrel(0);
        host.StartServer();
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        for (var i = 0; i < 30; i++)
        {
            var oversized = new StreamContent(new NonSeekableStream(new byte[MaterialsMeController.EventsMaxBodyBytes + 1]))
            {
                Headers = { { "Content-Type", "application/json" } },
            };
            await (await client.PostAsync(BffRoutes.Events, oversized, Ct)).ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
        }

        (await client.GetAsync(BffRoutes.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "błędy klienta nie otwierają wyłącznika");
    }

    /// <summary>
    /// Predykat ponowień i wyłącznika wprost: błąd wysyłania z <see cref="Microsoft.AspNetCore.Http.BadHttpRequestException"/>
    /// w łańcuchu (tak <c>SocketsHttpHandler</c> opakowuje błąd odczytu ciała klienta) nie jest awarią; ten sam błąd bez
    /// przyczyny po stronie klienta — jest. W potoku standardowym migawka żądania (do ponowień) czyta ciało, zanim
    /// zadziała wyłącznik, więc test wyżej przechodzi także bez tego wyjątku — predykat jest obroną na wypadek zmiany potoku.
    /// </summary>
    [Fact]
    public void A_send_failure_caused_by_the_client_body_is_not_a_transient_failure()
    {
        var clientCaused = new HttpRequestException("Error while copying content to a stream.",
            new Microsoft.AspNetCore.Http.BadHttpRequestException("Za duże ciało.", 413));
        var serviceCaused = new HttpRequestException("Connection refused.");

        MaterialsClient.IsTransientFailure(Polly.Outcome.FromException<HttpResponseMessage>(clientCaused), Ct).Should().BeFalse();
        MaterialsClient.IsTransientFailure(Polly.Outcome.FromException<HttpResponseMessage>(serviceCaused), Ct).Should().BeTrue();
        MaterialsClient.IsTransientFailure(Polly.Outcome.FromException<HttpResponseMessage>(serviceCaused), new CancellationToken(canceled: true))
            .Should().BeFalse("klient przerwał żądanie");
    }

    public static TheoryData<string, string, bool> ServiceUnavailableResponses => new()
    {
        { "application/problem+json", """{"status":503,"code":"retry_later"}""", false },
        { "application/problem+json", """{"status":503,"code":"search_unavailable"}""", false },
        { "application/problem+json", """{"status":503,"code":"maintenance"}""", true },
        { "application/json", """{"code":"search_unavailable"}""", true },
        { "text/html", "<html>Service Unavailable</html>", true },
    };

    [Theory]
    [MemberData(nameof(ServiceUnavailableResponses))]
    public void Only_a_service_problem_503_with_retry_after_is_excluded(string mediaType, string body, bool transient)
    {
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new BufferedResponseContent(Encoding.UTF8.GetBytes(body)) { Headers = { { "Content-Type", mediaType } } },
            Headers = { { "Retry-After", "1" } },
        };

        MaterialsClient.IsTransientFailure(Polly.Outcome.FromResult(response), Ct).Should().Be(transient);
    }

    public static TheoryData<byte[]> UninspectableProblems()
    {
        var invalidUtf8 = Encoding.UTF8.GetBytes("{\"status\":503,\"code\":\"retry_?\"}");
        invalidUtf8[Array.IndexOf(invalidUtf8, (byte)'?')] = 0xC3; // początek dwubajtowego znaku bez kontynuacji
        return
        [
            invalidUtf8,
            Encoding.UTF8.GetBytes("""{"status":503,"code":503}"""),
            Encoding.UTF8.GetBytes("""{"status":503,"code":{"value":"retry_later"}}"""),
            Encoding.UTF8.GetBytes("""{"status":503,"code":null}"""),
            Encoding.UTF8.GetBytes("""["retry_later"]"""),
            Encoding.UTF8.GetBytes("{\"code\":\"retry_later\",\"x\":" + new string('[', 200) + new string(']', 200) + "}"),
            Encoding.UTF8.GetBytes("{\"code\":\"retry_later\",\"x\":\"" + new string('a', 4_000_000) + "\""),
            Encoding.UTF8.GetBytes("nie-json"),
        ];
    }

    [Theory]
    [MemberData(nameof(UninspectableProblems))]
    public void A_service_503_problem_that_cannot_be_inspected_is_transient_without_throwing(byte[] body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new BufferedResponseContent(body) { Headers = { { "Content-Type", "application/problem+json" } } },
            Headers = { { "Retry-After", "1" } },
        };

        var inspect = () => MaterialsClient.IsTransientFailure(Polly.Outcome.FromResult(response), Ct);

        inspect.Should().NotThrow().Which.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_service_response_over_the_buffer_limit_is_502_downstream_response_too_large(bool chunked)
    {
        var big = Encoding.UTF8.GetBytes("{\"items\":[\"" + new string('x', 2000) + "\"]}");
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = chunked
                ? new StreamContent(new NonSeekableStream(big)) { Headers = { { "Content-Type", "application/json" } } }
                : new ByteArrayContent(big) { Headers = { { "Content-Type", "application/json" } } },
        }));
        await using var host = fixture.MentalWith(() => stub, ("Downstream:Materials:MaxResponseBodyBytes", "1024"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.GetAsync(BffRoutes.Sync, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadGateway, "downstream.response_too_large");
        await (await client.GetAsync($"{BffRoutes.Contents}/sen", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadGateway, "downstream.response_too_large");
        stub.Calls.Should().Be(2, "za duża odpowiedź nie jest awarią przejściową — bez ponowień");
    }

    [Fact]
    public async Task A_service_response_exactly_at_the_buffer_limit_passes_whole()
    {
        var body = Encoding.UTF8.GetBytes("{\"items\":[\"" + new string('x', 1024 - 14) + "\"]}");
        body.Length.Should().Be(1024);
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new NonSeekableStream(body)) { Headers = { { "Content-Type", "application/json" } } },
        }));
        await using var host = fixture.MentalWith(() => stub, ("Downstream:Materials:MaxResponseBodyBytes", "1024"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.GetAsync(BffRoutes.Sync, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(body);
    }

    [Fact]
    public void The_default_buffer_limit_is_64_mib()
        => new MaterialsServiceOptions().MaxResponseBodyBytes.Should().Be(64L * 1024 * 1024);

    public static TheoryData<string, string> NotServiceAnswers => new()
    {
        { "text/html", "<html>Service Unavailable</html>" },
        { "application/json", """{"code":"search_unavailable"}""" },
        { "application/problem+json", """{"status":503,"code":"maintenance"}""" },
    };

    [Theory]
    [MemberData(nameof(NotServiceAnswers))]
    public async Task A_503_with_retry_after_that_is_not_a_service_problem_is_retried_and_opens_the_circuit(string mediaType, string body)
    {
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType),
            Headers = { { "Retry-After", "0" } },
        }));
        await using var host = fixture.MentalWith(() => stub, SensitiveBreaker, ("Downstream:Materials:Resilience:Retry:MaxRetryAttempts", "1"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        (await client.GetAsync(BffRoutes.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        stub.Calls.Should().Be(2, "taki 503 jest awarią przejściową — GET ponowiony");

        for (var i = 0; i < 15; i++)
            await client.GetAsync(BffRoutes.Contents, Ct);

        var afterBurst = await client.GetAsync(BffRoutes.Contents, Ct);
        await afterBurst.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
    }

    /// <summary>Strumień bez długości: <see cref="StreamContent"/> przesyła go kawałkami, bez <c>Content-Length</c>.</summary>
    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}
