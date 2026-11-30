using System.Net;
using Materials.IntegrationTests.Infrastructure;

namespace Materials.IntegrationTests;

[Collection("app")]
public class HealthTests(MaterialsAppFixture fixture)
{
    [Fact]
    public async Task Health_returns_200()
        => (await fixture.CreateClient(TestIdentity.Internal()).GetAsync("/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);

    [Fact]
    public async Task Health_is_available_anonymously()
        => (await fixture.CreateAnonymousClient().GetAsync("/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);
}
