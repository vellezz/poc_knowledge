using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Storage;

public sealed class S3StorageHealthCheck(S3MediaStorage storage) : IHealthCheck
{
    public const string Name = "storage";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await storage.ProbeAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Magazyn plików niedostępny.", e);
        }
    }
}
