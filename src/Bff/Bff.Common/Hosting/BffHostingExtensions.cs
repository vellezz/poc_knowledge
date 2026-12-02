using Bff.Common.Authentication;
using Bff.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Hosting;

public static class BffHostingExtensions
{
    public static IServiceCollection AddBffDefaults(this IServiceCollection services)
    {
        services.AddBffAuthentication();
        services.AddBffProblems();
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
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
        });
        app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx BFF-a (401 z uwierzytelnienia, 404 z trasowania) dostaje problem+json

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks(BffHealth.LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks(BffHealth.ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(BffHealth.Ready) })
            .AllowAnonymous().DisableRateLimiting();
        app.MapControllers();
        return app;
    }
}
