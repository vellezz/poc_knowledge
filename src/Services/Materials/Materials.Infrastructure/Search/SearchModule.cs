using Materials.Infrastructure.Search.Editorial;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Search;

public static class SearchModule
{
    public static IServiceCollection AddSearch(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MeilisearchOptions>()
            .Bind(configuration.GetSection(MeilisearchOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => Uri.TryCreate(o.Url, UriKind.Absolute, out _), "Meilisearch:Url musi być adresem bezwzględnym.")
            .ValidateOnStart();
        services.AddMeilisearchIndex();
        services.AddOptions<EditorialSearchOptions>().BindConfiguration(EditorialSearchOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<EditorialIndex>();
        services.AddSingleton<EditorialSearch>();
        return services;
    }
}
