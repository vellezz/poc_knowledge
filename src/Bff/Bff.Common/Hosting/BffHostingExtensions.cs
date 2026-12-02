using Bff.Common.Authentication;
using Bff.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Hosting;

/// <summary>
/// Wspólne ustawienia hosta BFF-a: uwierzytelnienie własnym odbiorcą (<see cref="BffAuthentication"/>), problemy z
/// <c>code</c> (<see cref="BffProblems"/>), liveness <c>/health/live</c> i kontrolery MVC projektu BFF-a.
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

        // Liveness dla platformy (sam proces BFF-a, bez serwisu), poza /v1.
        app.MapHealthChecks("/health/live").AllowAnonymous();
        app.MapControllers();
        return app;
    }
}
