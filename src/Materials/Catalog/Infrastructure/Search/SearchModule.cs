using Materials.Catalog.Infrastructure.Search.Indexing;
using Materials.Shared.Outbox;

namespace Materials.Catalog.Infrastructure.Search;

public static class SearchModule
{
    /// <summary>Opcje <c>Meilisearch</c> (sprawdzane przy starcie), indeks wyszukiwania i subskrybent zdarzeń outboxa.</summary>
    public static IServiceCollection AddSearch(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MeilisearchOptions>()
            .Bind(configuration.GetSection(MeilisearchOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => Uri.TryCreate(o.Url, UriKind.Absolute, out _), "Meilisearch:Url musi być adresem bezwzględnym.")
            .ValidateOnStart();
        services.AddMeilisearchIndex();
        services.AddScoped<IEventSubscriber, SearchIndexingSubscriber>();
        // Tylko raport /health (monitoring): bez silnika nie działa wyszukiwanie, reszta serwisu jest gotowa.
        services.AddHealthChecks().AddCheck<MeilisearchHealthCheck>(MeilisearchHealthCheck.Name);
        return services;
    }
}
