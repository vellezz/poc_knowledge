using System.Net;
using System.Text.Json;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace Materials.IntegrationTests;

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
    public async Task Ready_checks_only_the_database()
    {
        var report = await ReportAsync("/health/ready");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("sqlserver", "Healthy")]);
    }

    [Fact]
    public async Task The_monitoring_report_covers_every_dependency()
    {
        var report = await ReportAsync("/health");

        report.GetProperty("status").GetString().Should().Be("Healthy");
        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("sqlserver", "Healthy"), ("migrations", "Healthy"), ("meilisearch", "Healthy"), ("rabbitmq", "Healthy")]);
    }

    [Fact]
    public async Task Startup_checks_only_that_the_schema_is_migrated()
    {
        var report = await ReportAsync("/health/startup");

        report.GetProperty("checks").EnumerateObject().Select(c => (c.Name, c.Value.GetString()))
            .Should().BeEquivalentTo([("migrations", "Healthy")]);
    }

    [Fact]
    public async Task Without_a_usable_database_the_pod_is_live_but_neither_started_nor_ready()
    {
        // A database that does not exist: unmigrated for the startup probe, unreachable for readiness.
        var connection = new SqlConnectionStringBuilder(fixture.SqlConnectionString)
        {
            InitialCatalog = "materials_missing_" + Guid.NewGuid().ToString("N")[..12],
            ConnectTimeout = 2,
        };
        await using var host = fixture.WithConnectionString(connection.ConnectionString);
        using var client = host.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        (await client.GetAsync("/health/live", ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready", ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/startup", ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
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
