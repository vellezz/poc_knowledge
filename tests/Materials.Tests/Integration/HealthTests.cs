using System.Net;
using System.Text.Json;
using Materials.Tests.Integration.Infrastructure;

namespace Materials.Tests.Integration;

[Collection("app")]
public class HealthTests(MaterialsAppFixture fixture)
{
    [Fact]
    public async Task Health_returns_200()
        => (await fixture.CreateClient(TestIdentity.Scoped("u-1")).GetAsync("/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);

    [Fact]
    public async Task Health_is_available_anonymously()
        => (await fixture.CreateAnonymousClient().GetAsync("/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);

    [Fact]
    public async Task Live_checks_no_dependency()
    {
        var report = await ReportAsync("/health/live");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Ready_checks_sql_server_and_meilisearch_and_no_broker_without_a_transport()
    {
        var report = await ReportAsync("/health/ready");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("sqlserver", "Healthy"), ("meilisearch", "Healthy")]);
    }

    [Fact]
    public async Task Ready_is_503_when_meilisearch_is_unreachable()
    {
        await using var host = fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:1");
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<JsonElement> ReportAsync(string path)
    {
        using var response = await fixture.CreateAnonymousClient().GetAsync(path, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
    }
}
