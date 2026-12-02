using System.Net;
using Admin.Bff.Tests.Infrastructure;

namespace Admin.Bff.Tests.Http;

/// <summary>Sondy Kubernetes BFF-a panelu: bez tokenu i niezależne od serwisu.</summary>
public class HealthTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_and_readiness_need_no_token_and_stay_up_while_the_service_is_down()
    {
        var downstream = new StubDownstream(_ => throw new HttpRequestException("serwis niedostępny"));
        await using var bff = new AdminBffHost(downstream);
        using var client = bff.CreateClient();

        (await client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Calls.Should().Be(0, "sondy nie wołają serwisu");
    }
}
