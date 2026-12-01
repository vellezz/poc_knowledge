using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Materials.Shared.Http;

/// <summary>
/// Rejestracja kontrolerów MVC z wiązaniem żądania takim jak w pierwotnym minimal API:
/// <list type="bullet">
/// <item>ciało: typ inny niż JSON to 415, brak wymaganego ciała albo nieczytelny JSON to 400 <c>bad_request</c> przed
/// filtrami akcji (<see cref="JsonBodyFilter"/>, stan modelu); głębokość JSON do 64;</item>
/// <item>parametry zapytania i trasy: <see cref="QueryValueModelBinderProvider"/> (tekst z połączonymi powtórzeniami,
/// pusta liczba lub identyfikator to błąd), błąd zgłaszany 400 <c>bad_request</c> po filtrach tożsamości i języka
/// (<see cref="QueryBindingFailureFilter"/>);</item>
/// <item>MVC niczego nie waliduje sam i nie wymaga pól z typów nienullowalnych — o poprawności treści rozstrzyga
/// aplikacja (422 z <c>errors</c>);</item>
/// <item>odpowiedzi 4xx bez treści (400 z wiązania, 415) uzupełnia middleware stron statusu, jak każdą inną.</item>
/// </list>
/// </summary>
public static class ApiControllers
{
    /// <summary>Głębokość JSON ciała: domyślna serializatora (jak <c>JsonOptions</c> minimal API), nie 32 z MVC.</summary>
    public const int JsonMaxDepth = 64;

    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelValidatorProviders.Clear();
                options.ModelBinderProviders.Insert(0, new QueryValueModelBinderProvider());
                options.Filters.Add(new JsonBodyFilter());
                options.Filters.Add(new ReaderParametersFilter());
                options.Filters.Add(new QueryBindingFailureFilter());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(StatusCodes.Status400BadRequest);
            });

        // Ciała czyta serializator MVC; ustawienia jak w minimal API (różniły się głębokością i koderem).
        services.AddOptions<JsonOptions>().Configure<IOptions<HttpJsonOptions>>((mvc, http) =>
        {
            mvc.JsonSerializerOptions.MaxDepth = JsonMaxDepth;
            mvc.JsonSerializerOptions.Encoder = http.Value.SerializerOptions.Encoder;
        });

        return services;
    }
}
