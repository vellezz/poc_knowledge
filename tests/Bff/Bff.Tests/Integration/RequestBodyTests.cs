using System.Net;
using System.Text;
using Bff.Experience.Shared.Controllers;
using Bff.Tests.Infrastructure;
using Materials.IntegrationTests.Catalog;
using Materials.IntegrationTests.Infrastructure;

namespace Bff.Tests.Integration;

/// <summary>
/// Ciała żądań (fix round 1, I2): limit jak w serwisie dla danej operacji (zdarzenia 1 MiB, batch — domyślne 30 000 000
/// bajtów Kestrela), przekroczenie to 413 <c>payload_too_large</c> w <c>problem+json</c>, ciało na granicy limitu
/// przechodzi do serwisu w całości, strumieniowo.
/// </summary>
[Collection("bff")]
public class RequestBodyTests(BffAppFixture fixture) : IAsyncLifetime
{
    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>JSON zdarzeń o dokładnie <paramref name="size"/> bajtach (wypełnienie w nieznanym polu).</summary>
    private static byte[] EventsBody(long size)
    {
        const string prefix = "{\"events\":[],\"wypelnienie\":\"";
        const string suffix = "\"}";
        return Encoding.UTF8.GetBytes(prefix + new string('x', (int)size - prefix.Length - suffix.Length) + suffix);
    }

    private static ByteArrayContent Json(byte[] body) => new(body) { Headers = { { "Content-Type", "application/json" } } };

    /// <summary>Treść bez <c>Content-Length</c> (przesyłana kawałkami).</summary>
    private static StreamContent Chunked(byte[] body)
        => new(new NonSeekableStream(body)) { Headers = { { "Content-Type", "application/json" } } };

    [Fact]
    public void The_bff_limits_equal_the_service_limits()
    {
        MaterialsMeController.EventsMaxBodyBytes.Should().Be(Materials.Api.Controllers.ClientEvents.MeEventsController.MaxBodyBytes);
        MaterialsCatalogController.BatchMaxBodyBytes.Should().Be(new Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerLimits().MaxRequestBodySize);
    }

    [Fact]
    public async Task An_events_body_over_the_limit_is_413_payload_too_large_without_calling_the_service()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));
        var body = EventsBody(MaterialsMeController.EventsMaxBodyBytes + 1);

        var declared = await client.PostAsync(BffRoutes.Events, Json(body), Ct);

        await declared.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
        declared.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        stub.Calls.Should().Be(0);
    }

    [Fact]
    public async Task A_chunked_events_body_over_the_limit_is_413_payload_too_large()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.PostAsync(BffRoutes.Events, Chunked(EventsBody(MaterialsMeController.EventsMaxBodyBytes + 1)), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
    }

    [Fact]
    public async Task A_batch_body_over_the_limit_is_413_payload_too_large()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "[]");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.PostAsync(BffRoutes.ContentsBatch, Chunked(new byte[MaterialsCatalogController.BatchMaxBodyBytes + 1]), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_events_body_exactly_at_the_limit_reaches_the_service_whole(bool chunked)
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));
        var body = EventsBody(MaterialsMeController.EventsMaxBodyBytes);

        var response = await client.PostAsync(BffRoutes.Events, chunked ? Chunked(body) : Json(body), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Requests.Single().Body.Should().Equal(body);
    }

    [Fact]
    public async Task The_real_service_accepts_an_events_body_at_the_limit_and_the_bff_answers_its_413_above_it()
    {
        using var client = fixture.MentalClient(Reader);

        var atLimit = await client.PostAsync(BffRoutes.Events, Json(EventsBody(MaterialsMeController.EventsMaxBodyBytes)), Ct);
        atLimit.StatusCode.Should().Be(HttpStatusCode.OK, await atLimit.Content.ReadAsStringAsync(Ct));

        using var service = fixture.Service.CreateClient(Reader);
        var direct = await service.PostAsync(Routes.Me.Events, Json(EventsBody(MaterialsMeController.EventsMaxBodyBytes + 1)), Ct);
        await direct.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
        var viaBff = await client.PostAsync(BffRoutes.Events, Json(EventsBody(MaterialsMeController.EventsMaxBodyBytes + 1)), Ct);
        await viaBff.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
    }

    /// <summary>Strumień bez długości: <see cref="StreamContent"/> wysyła go bez <c>Content-Length</c>.</summary>
    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}
