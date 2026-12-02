using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Persistence.Write;

internal sealed class MigrationsAppliedHealthCheck(MaterialsWriteDbContext db) : IHealthCheck
{
    public const string Name = "migrations";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        return pending.Any()
            ? new HealthCheckResult(context.Registration.FailureStatus, "Schemat bazy nie jest zmigrowany.")
            : HealthCheckResult.Healthy();
    }
}
