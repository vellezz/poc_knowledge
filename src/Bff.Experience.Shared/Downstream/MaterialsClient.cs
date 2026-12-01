using Bff.Experience.Shared.Clients.Materials;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Refit;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Rejestracja klienta serwisu materiałów (<see cref="IMaterialsApi"/>, wygenerowany Refitterem): adres z
/// <c>Downstream:Materials:BaseAddress</c>, token użytkownika przekazywany bez zmian
/// (<see cref="UserTokenForwardingHandler"/>), standardowa odporność z <c>Microsoft.Extensions.Http.Resilience</c>
/// (limit czasu próby i całości, wyłącznik) z ponowieniami tylko dla GET/HEAD. Ustawienia odporności można nadpisać
/// w <c>Downstream:Materials:Resilience</c> (kształt <see cref="HttpStandardResilienceOptions"/>).
/// </summary>
public static class MaterialsClient
{
    /// <summary>Nazwa klienta w <see cref="IHttpClientFactory"/> (testy podmieniają jego główną obsługę).</summary>
    public const string HttpClientName = "Materials";

    public const string ConfigurationSection = "Downstream:Materials";

    /// <summary>Metody, które wolno ponowić: tylko bezpieczne odczyty. Zapis (POST zdarzeń, batch) idzie najwyżej raz.</summary>
    private static readonly HttpMethod[] NotRetried =
    [
        HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete, HttpMethod.Options, HttpMethod.Trace, HttpMethod.Connect,
    ];

    public static IServiceCollection AddMaterialsClient(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<UserTokenForwardingHandler>();

        services.AddHttpClient(HttpClientName, (sp, client) =>
            {
                var address = sp.GetRequiredService<IConfiguration>()[$"{ConfigurationSection}:BaseAddress"] is { Length: > 0 } value
                    ? value
                    : throw new InvalidOperationException($"Brak wymaganej konfiguracji '{ConfigurationSection}:BaseAddress'.");
                client.BaseAddress = new Uri(address, UriKind.Absolute);
                client.Timeout = Timeout.InfiniteTimeSpan; // czas pilnuje potok odporności (próba i całość)
            })
            .AddHttpMessageHandler<UserTokenForwardingHandler>()
            .AddStandardResilienceHandler(options => options.Retry.DisableFor(NotRetried))
            .Configure(configuration.GetSection($"{ConfigurationSection}:Resilience"));

        var settings = new RefitSettings(new RawBodyContentSerializer(new SystemTextJsonContentSerializer()));
        services.AddTransient(sp => RestService.For<IMaterialsApi>(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName), settings));

        return services;
    }
}
