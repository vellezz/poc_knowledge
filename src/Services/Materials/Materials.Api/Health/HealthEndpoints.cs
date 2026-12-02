using System.Text.Json;
using Materials.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Api.Health;

/// <summary>
/// Sprawdzenia zdrowia poza <c>/v1</c>, bez uwierzytelnienia, bez limitów żądań i poza dokumentem OpenAPI (adresy i
/// znaczniki: <see cref="HealthTags"/>):
/// <list type="bullet">
/// <item><c>/health/live</c> (liveness) — tylko proces, bez zależności: 200, dopóki proces odpowiada;</item>
/// <item><c>/health/ready</c> (readiness) — SQL Server oraz, gdy skonfigurowano sekcję <c>Storage</c>, magazyn plików
/// (sprawdzenia ze znacznikiem <see cref="HealthTags.Ready"/>). Awaria magazynu wyłącza instancję z rotacji (decyzja planu R7).
/// Serwis obsługuje HTTP bez brokera (zapisy idą do outboxa), a bez Meilisearch nie działa tylko wyszukiwanie;</item>
/// <item><c>/health/startup</c> (startup) — schemat bazy zmigrowany (<see cref="HealthTags.Startup"/>);</item>
/// <item><c>/health</c> (monitoring) — pełny raport: SQL Server, migracje, magazyn plików (jeśli skonfigurowany), RabbitMQ
/// (połączenie magistrali), Meilisearch.</item>
/// </list>
/// Stan zdegradowany albo niezdrowy któregokolwiek sprawdzenia → 503, inaczej 200. Odpowiedź:
/// <c>{"status": …, "checks": {nazwa: stan}}</c> — bez opisów i wyjątków (żadnych adresów, łańcuchów połączeń, komunikatów).
/// </summary>
public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapMaterialsHealth(this IEndpointRouteBuilder endpoints)
    {
        Map(endpoints, HealthTags.ReportPath, _ => true);
        Map(endpoints, HealthTags.LivePath, _ => false);
        Map(endpoints, HealthTags.ReadyPath, check => check.Tags.Contains(HealthTags.Ready));
        Map(endpoints, HealthTags.StartupPath, check => check.Tags.Contains(HealthTags.Startup));
        return endpoints;
    }

    // Probes must answer even when the platform has no token and the API is throttled.
    private static void Map(IEndpointRouteBuilder endpoints, string path, Func<HealthCheckRegistration, bool> predicate)
        => endpoints.MapHealthChecks(path, Options(predicate)).AllowAnonymous().DisableRateLimiting();

    private static HealthCheckOptions Options(Func<HealthCheckRegistration, bool> predicate)
    {
        var options = new HealthCheckOptions { Predicate = predicate, ResponseWriter = WriteAsync };
        options.ResultStatusCodes[HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable;
        return options;
    }

    private static Task WriteAsync(HttpContext http, HealthReport report)
    {
        http.Response.ContentType = "application/json";
        return JsonSerializer.SerializeAsync(http.Response.Body, new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        }, JsonSerializerOptions.Web, http.RequestAborted);
    }
}
