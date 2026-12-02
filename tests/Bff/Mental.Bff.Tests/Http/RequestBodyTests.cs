using System.Net;
using System.Text;
using System.Text.Json;
using Mental.Bff.Tests.Infrastructure;

namespace Mental.Bff.Tests.Http;

/// <summary>
/// Żądanie, którego BFF nie umie przekazać dalej, kończy się w BFF-ie problemem w kształcie serwisu
/// (<c>{ status, code: "bad_request" }</c>, bez słownika <c>errors</c>) i serwis nie jest wołany. Dotyczy zwłaszcza
/// zdarzeń bez wymaganego pola: nie mogą dotrzeć do serwisu z wartością domyślną (np. <c>occurredAt</c> z roku 1).
/// </summary>
public class RequestBodyTests
{
    private const string EventId = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task AssertBffBadRequest(HttpResponseMessage response, StubDownstream downstream)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        problem.RootElement.GetProperty("code").GetString().Should().Be("bad_request");
        problem.RootElement.TryGetProperty("errors", out _).Should().BeFalse("errors to w kontrakcie lista błędów 422, nie słownik wiązania");
        downstream.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"events":[{"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","type":"opened"}]}""")]
    [InlineData("""{"events":[{"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","type":"opened","occurredAt":null}]}""")]
    [InlineData("""{"events":[{"type":"opened","occurredAt":"2026-12-01T10:00:00Z"}]}""")]
    [InlineData("""{"events":[{"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","occurredAt":"2026-12-01T10:00:00Z"}]}""")]
    public async Task An_events_batch_without_a_required_member_is_400_and_never_reaches_the_service(string body)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().PostAsync("/v1/materials/me/events", Json(body), Ct);

        await AssertBffBadRequest(response, downstream);
    }

    [Fact]
    public async Task A_complete_event_reaches_the_service_with_its_own_time()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().PostAsync("/v1/materials/me/events",
            Json($$"""{"events":[{"clientEventId":"{{EventId}}","type":"opened","occurredAt":"2026-12-01T10:00:00+00:00"}]}"""), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Last.Body.Should().Contain("\"occurredAt\":\"2026-12-01T10:00:00+00:00\"").And.Contain(EventId);
    }

    [Theory]
    [InlineData("{\"events\":[")]
    [InlineData("")]
    public async Task A_malformed_or_missing_body_is_the_bffs_400(string body)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "[]");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().PostAsync("/v1/materials/contents/batch", Json(body), Ct);

        await AssertBffBadRequest(response, downstream);
    }

    [Fact]
    public async Task An_unreadable_number_in_the_query_is_the_bffs_400()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"items":[]}""");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/contents?limit=abc", Ct);

        await AssertBffBadRequest(response, downstream);
    }

    [Fact]
    public async Task A_non_json_body_is_415_with_its_code()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "[]");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().PostAsync("/v1/materials/contents/batch", new StringContent("ids=1", Encoding.UTF8, "text/plain"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"unsupported_media_type\"");
        downstream.Calls.Should().Be(0);
    }

    [Fact]
    public async Task An_events_body_over_1_mib_is_413_payload_too_large()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new MentalBffHost(downstream);
        bff.UseKestrel(0); // limit ciała akcji egzekwuje serwer (Kestrel), nie serwer testowy w pamięci
        var padding = new string('x', 1024 * 1024);

        var client = bff.Client();
        client.DefaultRequestHeaders.ExpectContinue = true; // serwer odpowiada 413, zanim klient wyśle ciało

        var response = await client.PostAsync("/v1/materials/me/events", Json($$"""{"events":[],"padding":"{{padding}}"}"""), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"payload_too_large\"");
        downstream.Calls.Should().Be(0);
    }
}
