using System.Net;

namespace Bff.Tests;

public class ScalarTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OpenApi_and_Scalar_are_off_when_the_flag_is_off()
    {
        await using var bff = new BffHost(new StubDownstream((_, _) => throw new HttpRequestException()), ("OpenApi:Enabled", "false"));
        using var client = bff.ClientWithToken(null);

        (await client.GetAsync("/openapi/public.json", Ct)).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await client.GetAsync("/scalar", Ct)).StatusCode.Should().NotBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_flag_serves_the_document_and_Scalar_without_a_token()
    {
        await using var bff = new BffHost(new StubDownstream((_, _) => throw new HttpRequestException()), ("OpenApi:Enabled", "true"));
        using var client = bff.ClientWithToken(null);

        (await client.GetAsync("/openapi/public.json", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/scalar", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
