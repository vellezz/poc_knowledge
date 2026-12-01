using Materials.Catalog.Infrastructure.Search;
using Materials.Shared.Outbox;

namespace Materials.Catalog.Application.Search;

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
        return services;
    }
}
