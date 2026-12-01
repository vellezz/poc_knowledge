using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Shared.Health;

/// <summary>
/// Sprawdzenia zdrowia poza <c>/v1</c>, bez uwierzytelnienia i poza dokumentem OpenAPI:
/// <c>/health/live</c> — proces odpowiada (bez zależności); <c>/health/ready</c> — zależności ze znacznikiem
/// <see cref="HealthTags.Ready"/> (SQL Server, RabbitMQ przy <c>Events:Transport = rabbitmq</c>, Meilisearch);
/// <c>/health</c> — jak dotąd adres zbiorczy, wszystkie sprawdzenia. Stan zdegradowany to także 503: serwis nie jest
/// gotowy do pełnej obsługi. Odpowiedź: <c>{"status": …, "checks": {nazwa: stan}}</c>, bez szczegółów błędów.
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
