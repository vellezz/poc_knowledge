using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Search;

public static class SearchModule
{
    /// <summary>
    /// Opcje <c>Meilisearch</c> (sprawdzane przy starcie) i indeks wyszukiwania. Indeks zasilają konsumenci własnych zdarzeń
    /// w Workerze (komenda <c>RefreshSearchDocument</c>).
    /// </summary>
    public static IServiceCollection AddSearch(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MeilisearchOptions>()
            .Bind(configuration.GetSection(MeilisearchOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => Uri.TryCreate(o.Url, UriKind.Absolute, out _), "Meilisearch:Url musi być adresem bezwzględnym.")
            .ValidateOnStart();
        services.AddMeilisearchIndex();
        // Tylko raport /health (monitoring): bez silnika nie działa wyszukiwanie, reszta serwisu jest gotowa.
        services.AddHealthChecks().AddCheck<MeilisearchHealthCheck>(MeilisearchHealthCheck.Name);
        return services;
    }
}
