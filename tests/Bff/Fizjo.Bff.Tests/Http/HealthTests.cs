using System.Net;
using Fizjo.Bff.Tests.Infrastructure;

namespace Fizjo.Bff.Tests.Http;

/// <summary>Sondy Kubernetes BFF-a fizjo: bez tokenu i niezależne od serwisu.</summary>
public class HealthTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_and_readiness_need_no_token_and_stay_up_while_the_service_is_down()
    {
        var downstream = new StubDownstream(HttpStatusCode.BadGateway, "{}");
        await using var bff = new FizjoBffHost(downstream);
        using var client = bff.CreateClient();

        (await client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Requests.Should().BeEmpty("sondy nie wołają serwisu");
    }
}
