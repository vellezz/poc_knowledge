using System.Net;
using Bff.Experience.Shared.Clients.Materials;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Refit;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Rejestracja klienta serwisu materiałów (<see cref="IMaterialsApi"/>, wygenerowany Refitterem): adres z
/// <c>Downstream:Materials:BaseAddress</c> (<see cref="MaterialsServiceOptions"/>, sprawdzany przy starcie), token
/// użytkownika przekazywany bez zmian (<see cref="UserTokenForwardingHandler"/>), standardowa odporność z
/// <c>Microsoft.Extensions.Http.Resilience</c> (limit czasu próby i całości — także na ciało odpowiedzi,
/// <see cref="ResponseBufferingHandler"/> — ponowienia tylko GET/HEAD, wyłącznik). Opcjonalna sekcja
/// <c>Downstream:Materials:Resilience</c> (kształt <see cref="HttpStandardResilienceOptions"/>) nadpisuje wartości
/// domyślne; jej brak niczego nie psuje.
/// </summary>
public static class MaterialsClient
{
    /// <summary>Nazwa klienta w <see cref="IHttpClientFactory"/> (testy podmieniają jego główną obsługę).</summary>
    public const string HttpClientName = "Materials";

    public const string ConfigurationSection = "Downstream:Materials";

    public const string ResilienceSection = ConfigurationSection + ":Resilience";

    /// <summary>Metody, których nie ponawiamy: wszystko poza bezpiecznymi odczytami (POST zdarzeń i batch idą najwyżej raz).</summary>
    private static readonly HttpMethod[] NotRetried =
    [
        HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete, HttpMethod.Options, HttpMethod.Trace, HttpMethod.Connect,
    ];

    public static IServiceCollection AddMaterialsClient(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<UserTokenForwardingHandler>();
        services.AddTransient<ResponseBufferingHandler>();
        services.AddOptions<MaterialsServiceOptions>().BindConfiguration(ConfigurationSection).ValidateDataAnnotations().ValidateOnStart();

        services.AddHttpClient(HttpClientName, (sp, client) =>
            {
                client.BaseAddress = sp.GetRequiredService<IOptions<MaterialsServiceOptions>>().Value.BaseUri();
                client.Timeout = Timeout.InfiniteTimeSpan; // czas pilnuje potok odporności (próba i całość)
            })
            .AddHttpMessageHandler<UserTokenForwardingHandler>()
            .AddStandardResilienceHandler()
            .Configure((options, sp) =>
            {
                // Sekcja jest opcjonalna: wiązana tylko, gdy istnieje (pusta sekcja to wartości domyślne).
                var section = sp.GetRequiredService<IConfiguration>().GetSection(ResilienceSection);
                if (section.Exists())
                {
                    section.Bind(options);
                }

                options.Retry.ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome));
                options.Retry.DisableFor(NotRetried); // owija ShouldHandle ustawione wyżej, więc po nim
                options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome));
            });

        // Wewnątrz potoku odporności: ciało odpowiedzi wczytywane w czasie próby.
        services.AddHttpClient(HttpClientName).AddHttpMessageHandler<ResponseBufferingHandler>();

        var settings = new RefitSettings(new RawBodyContentSerializer(new SystemTextJsonContentSerializer()));
        services.AddTransient(sp => RestService.For<IMaterialsApi>(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName), settings));

        return services;
    }

    /// <summary>
    /// Awaria przejściowa dla ponowień i wyłącznika: błąd połączenia, przekroczony czas, 5xx/408/429 — ale <b>nie</b> 503
    /// serwisu z <c>Retry-After</c> (<c>retry_later</c>, <c>search_unavailable</c>). To prawidłowa odpowiedź serwisu dla
    /// klienta (który dostaje ją z <c>Retry-After</c>), nie awaria transportu: nie jest ponawiana przez BFF i nie liczy
    /// się do wyłącznika — seria <c>search_unavailable</c> nie może wyłączyć wszystkich endpointów.
    /// </summary>
    public static bool IsTransientFailure(Outcome<HttpResponseMessage> outcome)
        => HttpClientResiliencePredicates.IsTransient(outcome) && !IsServiceAnswer(outcome.Result);

    private static bool IsServiceAnswer(HttpResponseMessage? response)
        => response is { StatusCode: HttpStatusCode.ServiceUnavailable } && response.Headers.RetryAfter is not null;
}
