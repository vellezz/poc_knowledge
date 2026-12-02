using Bff.Common.Authentication;
using Bff.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Hosting;

/// <summary>
/// Wspólne ustawienia hosta BFF-a: uwierzytelnienie własnym odbiorcą (<see cref="BffAuthentication"/>), problemy z
/// <c>code</c> (<see cref="BffProblems"/>), sondy <see cref="BffHealth"/> i kontrolery MVC projektu BFF-a.
/// </summary>
public static class BffHostingExtensions
{
    public static IServiceCollection AddBffDefaults(this IServiceCollection services)
    {
        services.AddBffAuthentication();
        services.AddBffProblems();
        // Błąd wiązania (nieczytelny lub niepełny JSON, brak ciała, limit=abc) i inne błędy klienta MVC to pusta odpowiedź,
        // którą strona kodów statusu zamienia w problem { status, code } — jak w serwisie, bez słownika "errors".
        services.PostConfigure<ApiBehaviorOptions>(options =>
        {
            options.SuppressMapClientErrors = true;
            options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(StatusCodes.Status400BadRequest);
        });
        services.AddHealthChecks();
        return services;
    }

    public static WebApplication UseBffDefaults(this WebApplication app)
    {
        // Nieczytelne żądanie klienta (np. ciało ponad [RequestSizeLimit] → 413) ma status serwera, nie 500.
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx BFF-a (401 z uwierzytelnienia, 404 z trasowania) dostaje problem+json

        app.UseAuthentication();
        app.UseAuthorization();

        // Probes outside /v1 and OpenAPI; they must answer without a token or a rate-limit permit.
        app.MapHealthChecks(BffHealth.LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks(BffHealth.ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(BffHealth.Ready) })
            .AllowAnonymous().DisableRateLimiting();
        app.MapControllers();
        return app;
    }
}
