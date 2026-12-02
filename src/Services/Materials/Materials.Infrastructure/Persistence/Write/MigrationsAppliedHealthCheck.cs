using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Startup check (the template's <c>/health/startup</c>): the schema is migrated by the Migrator or a DBA script, never by
/// the service, so a pod must not take traffic until every migration of its build is applied.
/// </summary>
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
