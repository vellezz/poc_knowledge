using System.Net;
using System.Text.Json;
using Mental.Bff.Tests.Infrastructure;

namespace Mental.Bff.Tests.Http;

/// <summary>
/// Co BFF oddaje klientowi: typowaną odpowiedź serwisu (nieznane pola zostają), problem serwisu bez zmian (status, typ
/// treści, bajty) i nagłówki <c>Retry-After</c> i <c>WWW-Authenticate</c>.
/// </summary>
public class ResponseRelayTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_typed_response_keeps_unknown_members()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"items":[{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","slug":"a","future":{"x":1}}],"nextCursor":"c2","added":true}""");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        json.RootElement.GetProperty("nextCursor").GetString().Should().Be("c2");
        json.RootElement.GetProperty("added").GetBoolean().Should().BeTrue();
        json.RootElement.GetProperty("items")[0].GetProperty("future").GetProperty("x").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"status":400,"code":"invalid_parameter","detail":"x"}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"status":403,"code":"forbidden"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"status":404,"code":"not_found"}""")]
    [InlineData(HttpStatusCode.Conflict, """{"status":409,"code":"invalid_transition","errors":[{"code":"a","message":"b"}],"blockingCodes":["x"]}""")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"status":422,"code":"validation_failed","errors":[{"code":"a","message":"b","line":3}],"extra":null}""")]
    public async Task A_service_problem_passes_through_unchanged(HttpStatusCode status, string problem)
    {
        await using var bff = new MentalBffHost(StubDownstream.Json(status, problem, "application/problem+json"));

        var response = await bff.Client().GetAsync("/v1/materials/contents/a", Ct);

        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        response.Headers.ETag.Should().BeNull();
        response.Headers.CacheControl.Should().BeNull();
    }

    [Fact]
    public async Task Retry_after_of_a_service_503_passes_through()
    {
        var downstream = new StubDownstream((_, _) =>
        {
            var answer = StubDownstream.Response(HttpStatusCode.ServiceUnavailable, """{"status":503,"code":"search_unavailable"}""", "application/problem+json");
            answer.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(5));
            return Task.FromResult(answer);
        });
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/search?q=sen", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(5));
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("search_unavailable");
    }

    [Fact]
    public async Task Www_authenticate_of_a_service_401_passes_through()
    {
        var downstream = new StubDownstream((_, _) =>
        {
            var answer = StubDownstream.Response(HttpStatusCode.Unauthorized, """{"status":401,"code":"unauthorized"}""", "application/problem+json");
            answer.Headers.WwwAuthenticate.ParseAdd("Bearer error=\"invalid_token\"");
            return Task.FromResult(answer);
        });
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/me/courses", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be("Bearer error=\"invalid_token\"");
    }

    [Fact]
    public async Task An_unknown_bff_path_is_a_404_problem_of_the_bff()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/catalog/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"not_found\"");
        downstream.Calls.Should().Be(0);
    }
}
