namespace Materials.Infrastructure;

public static class HealthTags
{
    public const string LivePath = "/health/live";

    public const string ReadyPath = "/health/ready";

    public const string StartupPath = "/health/startup";

    public const string ReportPath = "/health";

    public const string Ready = "materials-readiness";

    public const string Startup = "materials-startup";
}
