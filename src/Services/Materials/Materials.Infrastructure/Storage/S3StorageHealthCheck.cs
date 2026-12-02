using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Storage;

/// <summary>Magazyn plików odpowiada i ma kubełek (zapytanie tylko do odczytu przy każdym sprawdzeniu).</summary>
internal sealed class S3StorageHealthCheck(S3MediaStorage storage) : IHealthCheck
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
            return new HealthCheckResult(context.Registration.FailureStatus, "Magazyn plików niedostępny.", e);
        }
    }
}
