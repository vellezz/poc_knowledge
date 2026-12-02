using Materials.Application.Search;
using Materials.Infrastructure.Search.Engine;
using Materials.Infrastructure.Search.Lemmas;
using Meilisearch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Search;

public static class SearchServiceCollectionExtensions
{
    /// <summary>
    /// Indeks Meilisearch i lematyzatory (singletony) oraz nazwany klient HTTP silnika: błędy API jako wyjątki klienta
    /// Meilisearch, a niedostępność silnika (sieć, limit czasu, 5xx) jako <see cref="SearchUnavailableException"/>.
    /// Opcje <see cref="MeilisearchOptions"/> konfiguruje host.
    /// </summary>
    public static IServiceCollection AddMeilisearchIndex(this IServiceCollection services)
    {
        services.AddSingleton<LemmatizerRegistry>();
        services.AddTransient<EngineFailureHandler>();
        services.AddHttpClient(MeilisearchIndex.HttpClientName, (sp, client) =>
            {
                client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<MeilisearchOptions>>().Value.Url);
                client.Timeout = Timeout.InfiniteTimeSpan; // limit czasu pilnuje EngineFailureHandler
            })
            .AddHttpMessageHandler(() => new MeilisearchMessageHandler())
            .AddHttpMessageHandler<EngineFailureHandler>();

        services.AddSingleton<MeilisearchIndex>();
        services.AddSingleton<ISearchIndex>(sp => sp.GetRequiredService<MeilisearchIndex>());
        services.AddSingleton<ISearchIndexMaintenance>(sp => sp.GetRequiredService<MeilisearchIndex>());
        return services;
    }
}
