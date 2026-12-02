namespace Bff.Common.Hosting;

/// <summary>
/// Kubernetes probe paths and the readiness tag of every BFF, in one place.
/// </summary>
/// <remarks>
/// Readiness deliberately checks no downstream service: a brief service outage must not take every BFF pod out of rotation
/// (the client would then get a gateway error instead of the BFF's 503 <c>downstream.unavailable</c>); the circuit breaker
/// of the service client handles it. A BFF does no work at startup (no schema, no warm-up) beyond options validated on
/// start, so there is no startup probe: readiness covers startup.
/// </remarks>
public static class BffHealth
{
    /// <summary>Liveness: only the process.</summary>
    public const string LivePath = "/health/live";

    /// <summary>Readiness: checks tagged <see cref="Ready"/> (none today; a BFF-local dependency would add one).</summary>
    public const string ReadyPath = "/health/ready";

    public const string Ready = "bff-readiness";
}
