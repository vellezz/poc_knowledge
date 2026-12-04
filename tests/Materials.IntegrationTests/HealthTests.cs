using System.Net;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.IntegrationTests;

[Collection("app")]
public class HealthTests(MaterialsAppFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_and_readiness_are_available_anonymously()
    {
        using var client = fixture.CreateAnonymousClient();

        (await client.GetAsync("/health", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_api_registers_the_database_and_the_bus_checks()
    {
        await using var host = fixture.Derive(_ => { });

        var report = await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(Ct);

        report.Entries.Keys.Should().BeEquivalentTo([MaterialsDbContext.HealthCheckName, MessagingModule.BusHealthCheckName]);
        report.Entries[MaterialsDbContext.HealthCheckName].Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Without_the_broker_the_api_stays_ready()
    {
        await using var host = fixture.WithSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@127.0.0.1:1/");
        using var client = host.CreateClient();

        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_a_usable_database_the_pod_is_live_but_not_ready()
    {
        var connection = new SqlConnectionStringBuilder(fixture.SqlConnectionString)
        {
            InitialCatalog = "materials_missing_" + Guid.NewGuid().ToString("N")[..12],
            ConnectTimeout = 2,
        };
        await using var host = fixture.WithConnectionString(connection.ConnectionString);
        using var client = host.CreateClient();

        (await client.GetAsync("/health", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Unreachable_meilisearch_does_not_fail_readiness()
    {
        await using var host = fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:1");
        using var client = host.CreateClient();

        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
