extern alias worker;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using WorkerProgram = worker::Program;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Sondy Kubernetes Workera: liveness bez zależności, readiness = SQL Server i magistrala (Worker bez brokera nie ma czego
/// robić), startup = schemat zmigrowany.
/// </summary>
[Collection("messaging")]
public class WorkerHealthTests(MessagingFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_the_broker_the_worker_is_live_but_not_ready()
    {
        await using var worker = new WebApplicationFactory<WorkerProgram>().WithWebHostBuilder(builder =>
        {
            fixture.App.UseServiceSettings(builder);
            builder.UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@127.0.0.1:1/");
        });
        using var client = worker.CreateClient();

        (await client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready", Ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/startup", Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "schemat jest zmigrowany");
    }
}
