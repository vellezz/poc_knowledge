using System.Text;
using Azure.Storage.Blobs;
using Media.Application.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Infrastructure.Storage;

public static class StorageModule
{
    private const string ProviderKey = "Storage:Provider";

    // Only the chosen storage is registered, so only its settings have to be there.
    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration)
    {
        return Provider(configuration) switch
        {
            StorageProvider.S3 => services.AddS3(configuration),
            StorageProvider.AzureBlob => services.AddAzureBlob(configuration),
            StorageProvider.Dfs => services.AddDfs(configuration),
            var other => throw new InvalidOperationException($"{ProviderKey}: magazyn '{other}' nie jest obsługiwany."),
        };
    }

    private static StorageProvider Provider(IConfiguration configuration)
    {
        var text = configuration[ProviderKey];
        if (string.IsNullOrWhiteSpace(text)) return StorageProvider.S3;
        if (Enum.GetNames<StorageProvider>().Contains(text, StringComparer.OrdinalIgnoreCase)) return Enum.Parse<StorageProvider>(text, ignoreCase: true);
        throw new InvalidOperationException($"{ProviderKey} to {string.Join(", ", Enum.GetNames<StorageProvider>())}, a jest '{text}'.");
    }

    private static IServiceCollection AddS3(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<S3StorageOptions>()
            .Bind(configuration.GetSection(S3StorageOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => IsHttpUrl(o.ServiceUrl), "Storage:S3:ServiceUrl musi być adresem http lub https.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || IsHttpUrl(o.PublicEndpoint),
                "Storage:S3:PublicEndpoint musi być adresem http lub https.")
            .ValidateOnStart();
        return services.AddStorageImplementation<S3MediaStorage>();
    }

    private static IServiceCollection AddAzureBlob(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AzureBlobStorageOptions>()
            .Bind(configuration.GetSection(AzureBlobStorageOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => CanSign(o.ConnectionString), "Storage:AzureBlob:ConnectionString musi zawierać nazwę i klucz konta.")
            .Validate(o => string.IsNullOrWhiteSpace(o.PublicEndpoint) || IsHttpUrl(o.PublicEndpoint),
                "Storage:AzureBlob:PublicEndpoint musi być adresem http lub https.")
            .ValidateOnStart();
        return services.AddStorageImplementation<AzureBlobMediaStorage>();
    }

    private static IServiceCollection AddDfs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DfsStorageOptions>()
            .Bind(configuration.GetSection(DfsStorageOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => Encoding.UTF8.GetByteCount(o.UrlSigningKey) >= DfsStorageOptions.SigningKeyMinBytes,
                $"Storage:Dfs:UrlSigningKey musi mieć co najmniej {DfsStorageOptions.SigningKeyMinBytes} bajty.")
            .ValidateOnStart();
        services.AddSingleton<DfsUrlSigner>();
        return services.AddStorageImplementation<DfsMediaStorage>();
    }

    private static IServiceCollection AddStorageImplementation<TStorage>(this IServiceCollection services)
        where TStorage : class, IMediaStorage, IStorageProbe
    {
        services.AddSingleton<TStorage>();
        services.AddSingleton<IMediaStorage>(sp => sp.GetRequiredService<TStorage>());
        services.AddSingleton<IStorageProbe>(sp => sp.GetRequiredService<TStorage>());
        return services;
    }

    private static bool CanSign(string connectionString)
    {
        try
        {
            return new BlobServiceClient(connectionString).CanGenerateAccountSasUri;
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return false;
        }
    }

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
