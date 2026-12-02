extern alias fizjo;
extern alias mental;
using System.Net.Http.Headers;
using Bff.Experience.Shared.Downstream;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Tests.Infrastructure;

/// <summary>
/// Serwis i oba BFF-y experience w jednym procesie testowym. Serwis to <see cref="MaterialsAppFixture"/> z
/// <c>tests/Materials.IntegrationTests</c> (SQL Server i Meilisearch na Testcontainers, host w pamięci); klient serwisu w każdym
/// BFF-ie (<see cref="MaterialsClient.HttpClientName"/>) dostaje jako główną obsługę HTTP host serwisu w pamięci —
/// reszta potoku BFF-a (przekazanie tokenu, odporność, klient Refit) działa jak w produkcji.
/// </summary>
public sealed class BffAppFixture : IAsyncLifetime
{
    /// <summary>Adres serwisu w konfiguracji BFF-a; host w pamięci przyjmuje dowolny.</summary>
    public const string ServiceAddress = "http://materials.test";

    private WebApplicationFactory<mental::Program>? _mental;
    private WebApplicationFactory<fizjo::Program>? _fizjo;

    public MaterialsAppFixture Service { get; } = new();

    public WebApplicationFactory<mental::Program> Mental => _mental ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public WebApplicationFactory<fizjo::Program> Fizjo => _fizjo ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await Service.InitializeAsync();
        _mental = Configure(new WebApplicationFactory<mental::Program>(), BffTokens.MentalAudience, Service.CreateServerHandler);
        _fizjo = Configure(new WebApplicationFactory<fizjo::Program>(), BffTokens.FizjoAudience, Service.CreateServerHandler);
    }

    public async ValueTask DisposeAsync()
    {
        if (_mental is not null)
            await _mental.DisposeAsync();
        if (_fizjo is not null)
            await _fizjo.DisposeAsync();
        await Service.DisposeAsync();
    }

    /// <summary>Klient BFF-a mental z tokenem tożsamości testowej i (o ile podany) nagłówkiem <c>Accept-Language</c>.</summary>
    public HttpClient MentalClient(TestIdentity identity, string? acceptLanguage = "pl")
        => CreateClient(Mental, BffTokens.For(identity), acceptLanguage);

    /// <summary>Klient BFF-a fizjo z tokenem tożsamości testowej i (o ile podany) nagłówkiem <c>Accept-Language</c>.</summary>
    public HttpClient FizjoClient(TestIdentity identity, string? acceptLanguage = "pl")
        => CreateClient(Fizjo, BffTokens.For(identity), acceptLanguage);

    /// <summary>Klient dowolnego hosta BFF z gotowym tokenem (<c>null</c>: bez nagłówka <c>Authorization</c>).</summary>
    public static HttpClient CreateClient<TEntryPoint>(WebApplicationFactory<TEntryPoint> factory, string? token, string? acceptLanguage = "pl")
        where TEntryPoint : class
    {
        var client = factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (acceptLanguage is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return client;
    }

    /// <summary>
    /// Osobny host BFF-a mental z inną główną obsługą klienta serwisu (atrapa awarii, licznik wywołań) i dodatkowymi
    /// ustawieniami (np. limity czasu odporności). Odstęp ponowień jest skrócony do 10 ms, żeby testy awarii nie czekały
    /// na domyślny wykładniczy backoff (2 s, 4 s, …). Wywołujący go zwalnia.
    /// </summary>
    public WebApplicationFactory<mental::Program> MentalWith(Func<HttpMessageHandler> primaryHandler, params (string Key, string Value)[] settings)
        => Mental.WithWebHostBuilder(builder =>
        {
            builder.UseSetting($"{MaterialsClient.ResilienceSection}:Retry:Delay", "00:00:00.010");
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(MaterialsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(primaryHandler));
        });

    /// <summary>
    /// Nowy host BFF-a (bez konfiguracji wspólnych hostów testowych) wyłącznie z podanym środowiskiem i ustawieniami —
    /// do sprawdzania startu z konfiguracją jak w produkcji. Główna obsługa klienta serwisu: host serwisu w pamięci.
    /// Wywołujący go zwalnia.
    /// </summary>
    public WebApplicationFactory<TEntryPoint> Bare<TEntryPoint>(string environment, params (string Key, string Value)[] settings)
        where TEntryPoint : class
        => new WebApplicationFactory<TEntryPoint>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(MaterialsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(Service.CreateServerHandler));
        });

    private static WebApplicationFactory<TEntryPoint> Configure<TEntryPoint>(
        WebApplicationFactory<TEntryPoint> factory, string audience, Func<HttpMessageHandler> serviceHandler)
        where TEntryPoint : class
        => factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("Auth:Audiences:0", audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
            builder.UseSetting($"{MaterialsClient.ConfigurationSection}:BaseAddress", ServiceAddress);
            // Bez sekcji Downstream:Materials:Resilience — wspólne hosty działają na wartościach domyślnych, jak w produkcji.
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(MaterialsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(serviceHandler));
        });
}
