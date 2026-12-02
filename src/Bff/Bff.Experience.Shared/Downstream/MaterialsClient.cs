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

                options.Retry.ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome, args.Context.CancellationToken));
                options.Retry.DisableFor(NotRetried); // owija ShouldHandle ustawione wyżej, więc po nim
                options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome, args.Context.CancellationToken));
            });

        // Wewnątrz potoku odporności: ciało odpowiedzi wczytywane w czasie próby.
        services.AddHttpClient(HttpClientName).AddHttpMessageHandler<ResponseBufferingHandler>();

        var settings = new RefitSettings(new RawBodyContentSerializer(new SystemTextJsonContentSerializer()));
        services.AddTransient(sp => RestService.For<IMaterialsApi>(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName), settings));

        return services;
    }

    /// <summary>Kody 503 serwisu, które są odpowiedzią dla klienta (z <c>Retry-After</c>), a nie awarią.</summary>
    private static readonly string[] ServiceUnavailableAnswers = ["retry_later", "search_unavailable"];

    /// <summary>
    /// Awaria przejściowa dla ponowień i wyłącznika: błąd połączenia, przekroczony czas, 5xx/408/429. Wyjątki:
    /// <list type="bullet">
    /// <item>awaria spowodowana <b>żądaniem klienta</b> — w łańcuchu wyjątków jest <see cref="Microsoft.AspNetCore.Http.BadHttpRequestException"/>
    /// (np. ciało ponad limit, nieczytelne ciało) albo klient przerwał żądanie — to nie usterka serwisu: jeden klient
    /// wysyłający za duże ciała nie może otworzyć wyłącznika dla wszystkich;</item>
    /// <item><b>odpowiedź serwisu</b> 503 w <c>application/problem+json</c> z <c>Retry-After</c> i kodem <c>retry_later</c>
    /// albo <c>search_unavailable</c> — prawidłowa odpowiedź dla klienta (dostaje ją z <c>Retry-After</c>): nie jest
    /// ponawiana i nie liczy się do wyłącznika. 503 z <c>Retry-After</c> bez takiego problemu (np. z proxy albo load
    /// balancera) pozostaje awarią.</item>
    /// </list>
    /// </summary>
    public static bool IsTransientFailure(Outcome<HttpResponseMessage> outcome, CancellationToken cancellationToken = default)
        => !cancellationToken.IsCancellationRequested
           && !IsCausedByClientRequest(outcome.Exception)
           && HttpClientResiliencePredicates.IsTransient(outcome)
           && !IsServiceAnswer(outcome.Result);

    private static bool IsCausedByClientRequest(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is Microsoft.AspNetCore.Http.BadHttpRequestException)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsServiceAnswer(HttpResponseMessage? response)
    {
        if (response is not { StatusCode: HttpStatusCode.ServiceUnavailable } || response.Headers.RetryAfter is null
            || response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            return false;
        }

        if (response.Content is not BufferedResponseContent buffered)
        {
            return false;
        }

        // Predykat potoku odporności nie może rzucić: cokolwiek, czego nie da się sprawdzić (zły JSON, za głęboki, kod nie
        // tekstowy albo z nieprawidłowym UTF-8), to "nie odpowiedź serwisu", czyli zwykła awaria przejściowa.
        try
        {
            using var problem = System.Text.Json.JsonDocument.Parse(buffered.Body);
            if (problem.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object
                || !problem.RootElement.TryGetProperty("code", out var code)
                || code.ValueKind != System.Text.Json.JsonValueKind.String)
            {
                return false;
            }

            foreach (var known in ServiceUnavailableAnswers)
            {
                if (code.ValueEquals(known))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
