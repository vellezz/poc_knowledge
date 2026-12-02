using Materials.Application.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Storage;

public static class StorageModule
{
    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(S3StorageOptions.Section);
        if (!section.Exists()) return services;

        services.AddOptions<S3StorageOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .Validate(o => IsHttpUrl(o.ServiceUrl), "Storage:ServiceUrl musi być adresem http lub https.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || IsHttpUrl(o.PublicEndpoint),
                "Storage:PublicEndpoint musi być adresem http lub https.")
            .ValidateOnStart();
        services.AddSingleton<S3MediaStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<S3MediaStorage>());
        services.AddHealthChecks().AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name, tags: [HealthTags.Ready]);
        return services;
    }

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
