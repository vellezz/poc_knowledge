using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// Błędy: problem serwisu przechodzi z tym samym statusem, <c>code</c> i <c>errors[]</c>; niedostępny serwis → 503
/// <c>downstream.unavailable</c>, przekroczony czas → 504 <c>downstream.timeout</c>; ponowienia tylko dla GET.
/// </summary>
[Collection("bff")]
public class DownstreamErrorTests(BffAppFixture fixture) : IAsyncLifetime
{
    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>To samo żądanie wprost do serwisu (z parametrami, które dokłada BFF) i przez BFF.</summary>
    private async Task<(HttpResponseMessage Service, HttpResponseMessage Bff)> BothAsync(TestIdentity identity, string serviceUrl, string bffUrl)
    {
        using var service = fixture.Service.CreateClient(identity with { Experience = "mental", Language = "pl" });
        using var bff = fixture.MentalClient(identity);
        return (await service.GetAsync(serviceUrl, Ct), await bff.GetAsync(bffUrl, Ct));
    }

    private static async Task ShouldBeTheSameProblemAsync(HttpResponseMessage service, HttpResponseMessage bff, HttpStatusCode status, string code)
    {
        var expected = await service.ShouldBeProblemAsync(status, code);
        var actual = await bff.ShouldBeProblemAsync(status, code);
        bff.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        foreach (var property in expected.EnumerateObject().Where(p => p.Name != "traceId"))
            JsonElement.DeepEquals(actual.GetProperty(property.Name), property.Value).Should().BeTrue(property.Name);
        actual.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(expected.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task A_service_403_passes_through_unchanged()
    {
        var (service, bff) = await BothAsync(TestIdentity.Admin("operator"), Routes.Catalog.Contents, BffRoutes.Contents);
        await ShouldBeTheSameProblemAsync(service, bff, HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task A_service_404_passes_through_unchanged()
    {
        var (service, bff) = await BothAsync(Reader, $"{Routes.Catalog.Contents}/nie-ma", $"{BffRoutes.Contents}/nie-ma");
        await ShouldBeTheSameProblemAsync(service, bff, HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task A_service_409_passes_through_unchanged()
    {
        using var op = fixture.Service.CreateClient(TestIdentity.Admin("operator"));
        await PublishAsync(op, "online");

        var (service, bff) = await BothAsync(Reader, $"{Routes.Catalog.Contents}/online/offline", $"{BffRoutes.Contents}/online/offline");
        await ShouldBeTheSameProblemAsync(service, bff, HttpStatusCode.Conflict, "offline_not_allowed");
    }

    [Fact]
    public async Task A_service_400_for_a_bad_parameter_passes_through_unchanged()
    {
        var (service, bff) = await BothAsync(Reader, $"{Routes.Catalog.Contents}?cursor=zepsuty", $"{BffRoutes.Contents}?cursor=zepsuty");
        await ShouldBeTheSameProblemAsync(service, bff, HttpStatusCode.BadRequest, "invalid_cursor");
    }

    [Fact]
    public async Task A_service_415_for_a_non_json_body_passes_through_unchanged()
    {
        using var bff = fixture.MentalClient(Reader);
        var response = await bff.PostAsync(BffRoutes.Events, new StringContent("{\"events\":[]}", Encoding.UTF8, "text/plain"), Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task A_422_with_errors_and_extra_members_passes_through_byte_for_byte()
    {
        const string problem = """{"type":"https://tools.ietf.org/html/rfc4918#section-11.2","title":"Unprocessable","status":422,"detail":"Zła partia.","code":"validation_failed","errors":[{"code":"events.too_many","message":"Za dużo.","field":"events"},{"code":"x","line":null,"message":"m"}],"extra":{"nested":null}}""";
        var stub = StubDownstream.Json(HttpStatusCode.UnprocessableEntity, problem, "application/problem+json");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
    }

    [Fact]
    public async Task Retry_after_of_a_service_503_passes_through()
    {
        var stub = new StubDownstream((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"status":503,"code":"retry_later"}""", Encoding.UTF8, "application/problem+json"),
            Headers = { { "Retry-After", "1" } },
        }));
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task An_unreachable_service_is_503_downstream_unavailable()
    {
        // Prawdziwe połączenie na zamknięty port: odmowa połączenia.
        await using var host = fixture.MentalWith(() => new SocketsHttpHandler(), ("Downstream:Materials:BaseAddress", $"http://127.0.0.1:{ClosedPort()}"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
        await (await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
    }

    [Fact]
    public async Task A_service_that_does_not_answer_in_time_is_504_downstream_timeout()
    {
        var stub = new StubDownstream(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("nieosiągalne");
        });
        await using var host = fixture.MentalWith(() => stub,
            ("Downstream:Materials:Resilience:AttemptTimeout:Timeout", "00:00:00.200"),
            ("Downstream:Materials:Resilience:TotalRequestTimeout:Timeout", "00:00:01"));
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.GetAsync($"{BffRoutes.Contents}/sen", Ct)).ShouldBeProblemAsync(HttpStatusCode.GatewayTimeout, "downstream.timeout");
        await (await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.GatewayTimeout, "downstream.timeout");
    }

    [Fact]
    public async Task A_failing_post_reaches_the_service_exactly_once_while_a_failing_get_is_retried()
    {
        var failing = StubDownstream.Json(HttpStatusCode.ServiceUnavailable, """{"status":503,"code":"retry_later"}""", "application/problem+json");
        await using var host = fixture.MentalWith(() => failing);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        failing.Calls.Should().Be(1, "POST nie jest ponawiany");

        await (await client.PostAsJsonAsync(BffRoutes.ContentsBatch, new { slugs = new[] { "sen" } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        failing.Calls.Should().Be(2, "batch to też POST");

        await (await client.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        failing.Calls.Should().BeGreaterThan(3, "GET jest ponawiany");
    }

    [Fact]
    public async Task A_post_that_fails_to_connect_is_not_retried()
    {
        var refusing = new StubDownstream((_, _) => throw new HttpRequestException("Odmowa połączenia.", new SocketException((int)SocketError.ConnectionRefused)));
        await using var host = fixture.MentalWith(() => refusing);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await (await client.PostAsync(BffRoutes.Events, JsonContent.Create(new { events = Array.Empty<object>() }), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
        refusing.Calls.Should().Be(1);

        await (await client.GetAsync(BffRoutes.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "downstream.unavailable");
        refusing.Calls.Should().BeGreaterThan(2);
    }

    [Fact]
    public async Task An_unknown_bff_path_is_a_404_problem_of_the_bff()
    {
        using var client = fixture.MentalClient(Reader);
        await (await client.GetAsync("/v1/catalog/contents", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await client.GetAsync($"{BffRoutes.MeContents}/nie-guid/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    private static int ClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port; // po zamknięciu nikt na nim nie słucha
    }
}
