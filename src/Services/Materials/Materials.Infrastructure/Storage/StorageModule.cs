using Materials.Application.Abstractions.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Storage;

public static class StorageModule
{
    /// <summary>
    /// Magazyn plików na S3 (SeaweedFS) z opcjami <c>Storage</c> sprawdzanymi przy starcie i sprawdzeniem gotowości.
    /// Bez sekcji <c>Storage</c> magazyn jest wyłączony: <see cref="IMediaStorage"/> nie jest zarejestrowany, a serwis
    /// startuje (materiały trzymają wtedy tylko identyfikatory mediów).
    /// </summary>
    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(S3StorageOptions.Section);
        if (!section.Exists()) return services;

        services.AddOptions<S3StorageOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .Validate(o => Uri.TryCreate(o.ServiceUrl, UriKind.Absolute, out _), "Storage:ServiceUrl musi być adresem bezwzględnym.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || Uri.TryCreate(o.PublicEndpoint, UriKind.Absolute, out _),
                "Storage:PublicEndpoint musi być adresem bezwzględnym.")
            .ValidateOnStart();
        services.AddSingleton<S3MediaStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<S3MediaStorage>());
        services.AddHealthChecks().AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name, tags: [HealthTags.Ready]);
        return services;
    }
}
