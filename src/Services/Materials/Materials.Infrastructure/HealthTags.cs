namespace Materials.Infrastructure;

/// <summary>
/// Kubernetes probe paths and the tags of the checks registered by <see cref="DependencyInjection.AddInfrastructure"/>:
/// one place for both service hosts, so the Api and the Worker map the same paths.
/// </summary>
public static class HealthTags
{
    /// <summary>Liveness: only the process, no dependency, so a broken dependency never restarts the pod.</summary>
    public const string LivePath = "/health/live";

    /// <summary>Readiness: the checks tagged <see cref="Ready"/>.</summary>
    public const string ReadyPath = "/health/ready";

    /// <summary>Startup: the checks tagged <see cref="Startup"/> (the schema is migrated; services never migrate themselves).</summary>
    public const string StartupPath = "/health/startup";

    /// <summary>Monitoring report: every check, including dependencies that do not gate traffic.</summary>
    public const string ReportPath = "/health";

    /// <summary>
    /// A dependency without which the pod must not get work: SQL Server, storage when configured and, only in the process
    /// that delivers the outbox and consumes (Worker), the bus. The Api needs neither the broker (writes go to the outbox)
    /// nor Meilisearch (search alone degrades to 503 <c>search_unavailable</c>). Deliberately not a library default such as
    /// MassTransit's "ready".
    /// </summary>
    public const string Ready = "materials-readiness";

    /// <summary>Checks that gate the startup probe: the database schema matches the deployed code.</summary>
    public const string Startup = "materials-startup";
}
