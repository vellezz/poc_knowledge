using System.Text.Json;
using Materials.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Api.Health;

/// <summary>
/// Sprawdzenia zdrowia poza <c>/v1</c>, bez uwierzytelnienia i poza dokumentem OpenAPI:
/// <list type="bullet">
/// <item><c>/health/live</c> (liveness) — tylko proces, bez zależności: 200, dopóki proces odpowiada;</item>
/// <item><c>/health/ready</c> (readiness) — SQL Server oraz, gdy skonfigurowano sekcję <c>Storage</c>, magazyn plików
/// (sprawdzenia ze znacznikiem <see cref="HealthTags.Ready"/>). Awaria magazynu wyłącza instancję z rotacji (decyzja planu R7).
/// Serwis obsługuje HTTP bez brokera (zapisy idą do outboxa), a bez Meilisearch nie działa tylko wyszukiwanie;</item>
/// <item><c>/health</c> (monitoring) — pełny raport: SQL Server, magazyn plików (jeśli skonfigurowany), RabbitMQ (połączenie
/// magistrali), Meilisearch.</item>
/// </list>
/// Stan zdegradowany albo niezdrowy któregokolwiek sprawdzenia → 503, inaczej 200. Odpowiedź:
/// <c>{"status": …, "checks": {nazwa: stan}}</c> — bez opisów i wyjątków (żadnych adresów, łańcuchów połączeń, komunikatów).
/// </summary>
public static class HealthEndpoints
{
    public const string All = "/health";
    public const string Live = "/health/live";
    public const string Ready = "/health/ready";

    public static IEndpointRouteBuilder MapMaterialsHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks(All, Options(_ => true)).AllowAnonymous();
        endpoints.MapHealthChecks(Live, Options(_ => false)).AllowAnonymous();
        endpoints.MapHealthChecks(Ready, Options(check => check.Tags.Contains(HealthTags.Ready))).AllowAnonymous();
        return endpoints;
    }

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
