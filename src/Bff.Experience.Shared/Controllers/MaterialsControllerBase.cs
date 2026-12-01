using System.Globalization;
using Bff.Experience.Shared.Clients.Materials;
using Bff.Experience.Shared.Composition;
using Bff.Experience.Shared.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Controllers;

/// <summary>
/// Wspólne zasady endpointów <c>/v1/materials/…</c> BFF-a experience:
/// <list type="bullet">
/// <item><c>experience</c> to zawsze stała BFF-a (<see cref="BffExperience"/>); klient nie ma jak jej podać —
/// kontrolery przekazują serwisowi tylko wymienione parametry zapytania, a <c>experience</c>, <c>experiences</c>
/// i <c>language</c> z adresu klienta są ignorowane.</item>
/// <item><c>language</c> pochodzi wyłącznie z <c>Accept-Language</c> (<see cref="AcceptLanguage"/>). Gdy nagłówek nie
/// spełnia reguł, BFF podaje serwisowi pusty <c>language</c>, a serwis odpowiada 400 <c>invalid_language</c> — dzięki temu
/// zostaje kolejność błędów kontraktu (zakres, ciało i <c>sub</c> przed językiem).</item>
/// <item>Wartości zapytania idą do serwisu tak, jak przyszły (powtórzony parametr: wartości połączone przecinkiem, jak
/// w serwisie); jedynie liczby (<c>limit</c>) trzeba odczytać, bo klient Refit jest typowany.</item>
/// <item>Odpowiedź i problem serwisu przechodzą bez zmian (<see cref="DownstreamResult"/>).</item>
/// </list>
/// </summary>
public abstract class MaterialsControllerBase(IMaterialsApi materials, BffExperience experience) : ControllerBase
{
    protected IMaterialsApi Materials => materials;

    /// <summary>Stały kod experience tego BFF-a.</summary>
    protected string Experience => experience.Code;

    /// <summary>Kod języka z <c>Accept-Language</c> albo pusty (serwis odpowie 400 <c>invalid_language</c>).</summary>
    protected string Language => AcceptLanguage.Resolve(Request.Headers) ?? string.Empty;

    /// <summary>Wartość parametru zapytania klienta jak w serwisie: brak → <c>null</c>, powtórzony → wartości po przecinku.</summary>
    protected string? Query(string name) => Request.Query.TryGetValue(name, out var values) ? values.ToString() : null;

    /// <summary>
    /// Liczba z zapytania (<c>limit</c>). Nieczytelnej wartości nie da się przekazać typowanym klientem, więc BFF odpowiada
    /// sam 400 <c>bad_request</c> (jak serwis) — chyba że język jest nierozpoznany: wtedy parametr jest pomijany, a serwis
    /// odpowiada 400 <c>invalid_language</c> (w kontrakcie język wygrywa z wartością zapytania).
    /// </summary>
    protected IActionResult? ReadInt(string name, string language, out int? value)
    {
        value = null;
        if (Query(name) is not { } text)
        {
            return null;
        }

        if (int.TryParse(text, CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
            return null;
        }

        return language.Length == 0
            ? null
            : BffProblems.Result(StatusCodes.Status400BadRequest, BffProblems.BadRequest, $"Parametr '{name}' musi być liczbą całkowitą.");
    }

    /// <summary>
    /// Ciało żądania klienta do przekazania serwisowi strumieniowo, bez wiązania i walidacji, z limitem rozmiaru takim jak
    /// w serwisie dla tej operacji. Zadeklarowana <c>Content-Length</c> ponad limit to od razu 413
    /// <c>payload_too_large</c> (serwis nie jest wołany); ciało bez długości przekraczające limit przerywa przekazywanie
    /// tym samym problemem (<see cref="LimitedRequestBodyStream"/>).
    /// </summary>
    protected IActionResult? OpenBody(long maxBytes, out Stream body)
    {
        body = Stream.Null;
        if (Request.ContentLength > maxBytes)
        {
            return BffProblems.Result(StatusCodes.Status413PayloadTooLarge, BffProblems.PayloadTooLarge,
                $"Ciało żądania może mieć najwyżej {maxBytes} bajtów.");
        }

        if (HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
        {
            feature.MaxRequestBodySize = maxBytes; // Kestrel: limit tej akcji zamiast domyślnych 30 MB
        }

        body = new LimitedRequestBodyStream(Request.Body, maxBytes);
        return null;
    }

    /// <summary>Odpowiedź serwisu bez zmian.</summary>
    protected static IActionResult Forward(HttpResponseMessage response) => new DownstreamResult(response);

    /// <summary>Szczegóły z ETagiem BFF-a (<see cref="ReaderDetailResult"/>).</summary>
    protected static IActionResult ForwardWithETag(HttpResponseMessage response) => new ReaderDetailResult(response);
}
