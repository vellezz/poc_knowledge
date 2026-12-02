using System.Net;
using System.Net.Http.Json;
using Mental.Bff.Tests.Infrastructure;

namespace Mental.Bff.Tests.Http;

/// <summary>
/// Awaria serwisu: brak połączenia → 503 <c>downstream.unavailable</c>, przekroczony czas → 504 <c>downstream.timeout</c>;
/// odczyty są ponawiane, zapisy (POST) trafiają do serwisu najwyżej raz.
/// </summary>
public class DownstreamFailureTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StubDownstream Unreachable() => new((_, _) => throw new HttpRequestException("Connection refused"));

    [Fact]
    public async Task An_unreachable_service_is_503_downstream_unavailable_after_retrying_the_read()
    {
        var downstream = Unreachable();
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"downstream.unavailable\"");
        downstream.Calls.Should().BeGreaterThan(1, "odczyt jest ponawiany");
    }

    [Fact]
    public async Task A_failing_post_reaches_the_service_exactly_once()
    {
        var downstream = Unreachable();
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/me/events", new { events = Array.Empty<object>() }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        downstream.Calls.Should().Be(1);
    }

    /// <summary>Wyłącznik czuły jak najbardziej się da: otwiera się po 2 przebiegach i 10% awarii.</summary>
    private static readonly (string, string)[] SensitiveBreaker =
    [
        ("Downstream:Materials:Resilience:CircuitBreaker:MinimumThroughput", "2"),
        ("Downstream:Materials:Resilience:CircuitBreaker:FailureRatio", "0.1"),
    ];

    [Fact]
    public async Task Repeated_service_503_answers_do_not_open_the_circuit()
    {
        var searchDown = true;
        var downstream = new StubDownstream((_, _) => Task.FromResult(searchDown
            ? StubDownstream.Response(HttpStatusCode.ServiceUnavailable, """{"status":503,"code":"search_unavailable"}""", "application/problem+json")
            : StubDownstream.Response(HttpStatusCode.OK, """{"items":[]}""")));
        await using var bff = new MentalBffHost(downstream, SensitiveBreaker);
        var client = bff.Client();

        for (var i = 0; i < 5; i++)
            (await (await client.GetAsync("/v1/materials/search?q=sen", Ct)).Content.ReadAsStringAsync(Ct)).Should().Contain("search_unavailable");
        searchDown = false;
        var afterwards = await client.GetAsync("/v1/materials/contents", Ct);

        afterwards.StatusCode.Should().Be(HttpStatusCode.OK, "503 serwisu nie otwiera wyłącznika dla pozostałych odczytów");
    }

    [Fact]
    public async Task Repeated_500s_open_the_circuit()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.InternalServerError, """{"status":500,"code":"internal_error"}""", "application/problem+json");
        await using var bff = new MentalBffHost(downstream, SensitiveBreaker);
        var client = bff.Client();

        for (var i = 0; i < 3; i++)
            await client.GetAsync("/v1/materials/contents", Ct);
        var calls = downstream.Calls;
        var response = await client.GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"downstream.unavailable\"");
        downstream.Calls.Should().Be(calls, "otwarty wyłącznik nie woła serwisu");
    }

    [Fact]
    public async Task A_service_that_does_not_answer_in_time_is_504_downstream_timeout()
    {
        var downstream = new StubDownstream(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            return StubDownstream.Response(HttpStatusCode.OK, "{}");
        });
        await using var bff = new MentalBffHost(downstream,
            ("Downstream:Materials:Resilience:AttemptTimeout:Timeout", "00:00:00.200"),
            ("Downstream:Materials:Resilience:TotalRequestTimeout:Timeout", "00:00:00.500"));

        var response = await bff.Client().GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"downstream.timeout\"");
    }
}
