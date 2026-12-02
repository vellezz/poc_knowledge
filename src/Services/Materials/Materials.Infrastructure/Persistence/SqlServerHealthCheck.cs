using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Persistence;

public sealed class SqlServerHealthCheck(MaterialsDbContext db) : IHealthCheck
{
    public const string Name = "sqlserver";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Baza danych niedostępna.");
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Baza danych niedostępna.", e);
        }
    }
}
