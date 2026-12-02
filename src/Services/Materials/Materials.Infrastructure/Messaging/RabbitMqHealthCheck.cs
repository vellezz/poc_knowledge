using MassTransit;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Messaging;

public sealed class RabbitMqHealthCheck(IBusControl bus) : IHealthCheck
{
    public const string Name = "rabbitmq";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var health = bus.CheckHealth();
            return Task.FromResult(health.Status == BusHealthStatus.Healthy
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"Magistrala RabbitMQ: {health.Description}", health.Exception));
        }
        catch (Exception e)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Magistrala RabbitMQ niedostępna.", e));
        }
    }
}
