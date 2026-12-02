using System.Text.Json;
using Materials.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Api.Health;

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
