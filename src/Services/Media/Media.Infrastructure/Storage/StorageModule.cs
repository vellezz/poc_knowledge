using Media.Application.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Infrastructure.Storage;

public static class StorageModule
{
    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<S3StorageOptions>()
            .Bind(configuration.GetSection(S3StorageOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => IsHttpUrl(o.ServiceUrl), "Storage:ServiceUrl musi być adresem http lub https.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || IsHttpUrl(o.PublicEndpoint),
                "Storage:PublicEndpoint musi być adresem http lub https.")
            .ValidateOnStart();
        services.AddSingleton<S3MediaStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<S3MediaStorage>());
        return services;
    }

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
