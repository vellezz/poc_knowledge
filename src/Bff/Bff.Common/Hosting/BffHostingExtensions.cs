using Bff.Common.Authentication;
using Bff.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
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
        services.AddHealthChecks();
        return services;
    }

    public static WebApplication UseBffDefaults(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx BFF-a (401 z uwierzytelnienia, 404 z trasowania) dostaje problem+json

        app.UseAuthentication();
        app.UseAuthorization();

        // Liveness dla platformy (sam proces BFF-a, bez serwisu), poza /v1.
        app.MapHealthChecks("/health/live").AllowAnonymous();
        app.MapControllers();
        return app;
    }
}
