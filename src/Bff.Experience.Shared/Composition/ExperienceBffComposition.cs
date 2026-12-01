using Bff.Experience.Shared.Auth;
using Bff.Experience.Shared.Controllers;
using Bff.Experience.Shared.Downstream;
using Bff.Experience.Shared.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Experience.Shared.Composition;

/// <summary>
/// Składanie hosta BFF-a experience. Host (<c>Bff.Mental</c>, <c>Bff.Fizjo</c>) woła tylko
/// <see cref="AddExperienceBff"/> ze swoim kodem experience i <see cref="UseExperienceBff"/>; reszta (konfiguracja
/// <c>Auth</c> z własnym odbiorcą, adres serwisu) jest w jego <c>appsettings.json</c>.
/// </summary>
public static class ExperienceBffComposition
{
    public static WebApplicationBuilder AddExperienceBff(this WebApplicationBuilder builder, string experience)
    {
        var services = builder.Services;
        services.AddSingleton(new BffExperience(experience));
        services.AddBffAuth();
        services.AddBffProblems();
        services.AddExceptionHandler<DownstreamExceptionHandler>(); // serwis niedostępny: 503, przekroczony czas: 504

        // Kontrolery z tej biblioteki (część aplikacji MVC). BFF niczego nie waliduje — reguły rozstrzyga serwis.
        services.AddControllers(options => options.ModelValidatorProviders.Clear())
            .AddApplicationPart(typeof(MaterialsCatalogController).Assembly);

        services.AddMaterialsClient(builder.Configuration);
        services.AddHealthChecks();
        return builder;
    }

    public static WebApplication UseExperienceBff(this WebApplication app)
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
