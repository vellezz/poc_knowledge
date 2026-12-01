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
    public async Task Ready_checks_only_the_database_of_both_contexts()
    {
        var report = await ReportAsync("/health/ready");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("sqlserver-catalog", "Healthy"), ("sqlserver-activity", "Healthy")]);
    }

    [Fact]
    public async Task The_monitoring_report_covers_every_dependency_and_no_broker_without_a_transport()
    {
        var report = await ReportAsync("/health");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("sqlserver-catalog", "Healthy"), ("sqlserver-activity", "Healthy"), ("meilisearch", "Healthy")]);
    }

    [Fact]
    public async Task Unreachable_meilisearch_fails_only_the_monitoring_report_and_leaks_no_details()
    {
        await using var host = fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:1");
        using var client = host.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        using var all = await client.GetAsync("/health", ct);
        var body = await all.Content.ReadAsStringAsync(ct);

        all.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        JsonDocument.Parse(body).RootElement.GetProperty("checks").GetProperty("meilisearch").GetString().Should().Be("Unhealthy");
        body.Should().NotContain("127.0.0.1").And.NotContainEquivalentOf("exception").And.NotContainEquivalentOf("password");
        (await client.GetAsync("/health/ready", ct)).StatusCode.Should().Be(HttpStatusCode.OK, "wyszukiwanie nie jest warunkiem gotowości");
        (await client.GetAsync("/health/live", ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<JsonElement> ReportAsync(string path)
    {
        using var response = await fixture.CreateAnonymousClient().GetAsync(path, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
    }
}
