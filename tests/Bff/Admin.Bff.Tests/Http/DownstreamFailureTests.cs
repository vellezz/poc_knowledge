using System.Net;

namespace Admin.Bff.Tests.Http;

public class DownstreamFailureTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_service_that_does_not_answer_in_time_is_504_downstream_timeout()
    {
        var downstream = new StubDownstream(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            return StubDownstream.Response(HttpStatusCode.OK, "{}");
        });
        await using var bff = new BffHost(downstream,
            ("Downstream:Materials:Resilience:AttemptTimeout:Timeout", "00:00:00.200"),
            ("Downstream:Materials:Resilience:TotalRequestTimeout:Timeout", "00:00:00.500"));

        var response = await bff.Client().GetAsync("/v1/materials/editorial/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"downstream.timeout\"");
    }

    [Fact]
    public async Task Retry_after_and_www_authenticate_of_a_service_error_pass_through_without_cache_headers()
    {
        var downstream = new StubDownstream((_, _) =>
        {
            var answer = StubDownstream.Response(HttpStatusCode.ServiceUnavailable, """{"status":503,"code":"database_busy"}""", "application/problem+json");
            answer.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1));
            answer.Headers.WwwAuthenticate.ParseAdd("Bearer error=\"invalid_token\"");
            return Task.FromResult(answer);
        });
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().GetAsync("/v1/materials/editorial/experiences", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(1));
        response.Headers.WwwAuthenticate.ToString().Should().Be("Bearer error=\"invalid_token\"");
        response.Headers.CacheControl.Should().BeNull();
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("""{"status":503,"code":"database_busy"}""");
    }

    [Fact]
    public async Task No_token_is_a_401_problem_of_the_bff()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new BffHost(downstream);

        var response = await bff.ClientWithToken(null).GetAsync("/v1/materials/editorial/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"unauthorized\"");
        downstream.Calls.Should().Be(0);
    }
}
