using System.Net;
using Bff.Common.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;
using Refit;

namespace Bff.Common.Downstream;

/// <summary>
/// Rejestracja wygenerowanego klienta Refit serwisu: adres z <c>Downstream:{Serwis}:BaseAddress</c> (sprawdzany przy
/// starcie), standardowa odporność z <c>Microsoft.Extensions.Http.Resilience</c> (limit czasu próby i całości, wyłącznik,
/// ponowienia tylko bezpiecznych odczytów: GET, HEAD, OPTIONS) i — po <see cref="AddUserTokenForwarding"/> — token
/// użytkownika przekazywany bez zmian. Opcjonalna sekcja <c>Downstream:{Serwis}:Resilience</c> (kształt
/// <see cref="HttpStandardResilienceOptions"/>) nadpisuje wartości domyślne.
/// </summary>
public static class DownstreamApiExtensions
{
    public static IHttpClientBuilder AddDownstreamApi<TApi>(this IServiceCollection services, IConfiguration configuration, string name)
        where TApi : class
    {
        var section = $"Downstream:{name}";
        var options = services.AddOptions<DownstreamOptions>(name).BindConfiguration(section).ValidateDataAnnotations();
        if (!BuildTimeDocumentGeneration.IsRunning)
            options.ValidateOnStart();

        var client = services
            .AddHttpClient(name, (provider, http) =>
                http.BaseAddress = new Uri(provider.GetRequiredService<IOptionsMonitor<DownstreamOptions>>().Get(name).BaseAddress!))
            .AddTypedClient(http => RestService.For<TApi>(http));

        client.AddStandardResilienceHandler().Configure(options =>
        {
            configuration.GetSection($"{section}:Resilience").Bind(options); // sekcja opcjonalna: jej brak to wartości domyślne
            options.Retry.DisableForUnsafeHttpMethods();
            options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsServiceFailure(args.Outcome));
        });

        return client;
    }

    /// <summary>
    /// Co otwiera wyłącznik: brak połączenia, przekroczony czas próby i 500/502/504. Nie liczy się 503, którym serwis
    /// odpowiada sam (<c>retry_later</c>, <c>search_unavailable</c>) — niedostępna wyszukiwarka nie może odciąć odczytów
    /// z bazy — ani inne odpowiedzi serwisu, ani żądanie przerwane przez klienta.
    /// </summary>
    private static bool IsServiceFailure(Outcome<HttpResponseMessage> outcome) => outcome switch
    {
        { Exception: HttpRequestException or TimeoutRejectedException } => true,
        { Result.StatusCode: HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout } => true,
        _ => false,
    };

    public static IHttpClientBuilder AddUserTokenForwarding(this IHttpClientBuilder client)
    {
        client.Services.AddHttpContextAccessor();
        client.Services.AddTransient<UserTokenForwardingHandler>();
        return client.AddHttpMessageHandler<UserTokenForwardingHandler>();
    }
}
