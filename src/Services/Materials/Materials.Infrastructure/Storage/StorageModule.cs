using Materials.Application.Storage;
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
            .Validate(o => IsHttpUrl(o.ServiceUrl), "Storage:ServiceUrl musi być adresem http lub https.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || IsHttpUrl(o.PublicEndpoint),
                "Storage:PublicEndpoint musi być adresem http lub https.")
            .ValidateOnStart();
        services.AddSingleton<S3MediaStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<S3MediaStorage>());
        if (section.GetValue<bool>(nameof(S3StorageOptions.CreateBucketIfMissing))) services.AddHostedService<S3BucketProvisioner>();
        services.AddHealthChecks().AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name, tags: [HealthTags.Ready]);
        return services;
    }

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
