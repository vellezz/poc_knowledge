using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Polly.Timeout;
using Refit;

namespace Bff.Common.Http;

/// <summary>
/// Odpowiedź wygenerowanego klienta Refit jako wynik akcji BFF-a:
/// <list type="bullet">
/// <item>sukces — status serwisu i typowana treść (204 bez treści);</item>
/// <item>błąd serwisu — status, <c>Content-Type</c> i treść problemu <b>bez zmian</b>;</item>
/// <item>brak odpowiedzi — przekroczony czas: 504 <c>downstream.timeout</c>, inna awaria (brak połączenia, otwarty
/// wyłącznik): 503 <c>downstream.unavailable</c>.</item>
/// </list>
/// Nagłówki serwisu ważne dla klienta przechodzą: <c>ETag</c> (wersja przy zapisie redakcyjnym), <c>Retry-After</c>,
/// <c>WWW-Authenticate</c>, a <c>Location</c> utworzonego zasobu — przetłumaczony na adres BFF-a.
/// </summary>
public static class ActionResultExtensions
{
    private static readonly string[] RelayedHeaders = [HeaderNames.ETag, HeaderNames.RetryAfter, HeaderNames.WWWAuthenticate];

    public static IActionResult ToActionResult<T>(this ControllerBase controller, IApiResponse<T> response)
        => response.IsSuccessful
            ? Relay(controller, response, new ObjectResult(response.Content) { StatusCode = (int)response.StatusCode! })
            : controller.ToActionResult((IApiResponse)response);

    public static IActionResult ToActionResult(this ControllerBase controller, IApiResponse response)
    {
        if (!response.IsReceived)
            return controller.Problem(statusCode: response.Error?.InnerException is TimeoutRejectedException
                ? StatusCodes.Status504GatewayTimeout
                : StatusCodes.Status503ServiceUnavailable);

        if (response.IsSuccessful)
            return Relay(controller, response, new StatusCodeResult((int)response.StatusCode!));

        var error = response.Error as ApiException;
        return Relay(controller, response, new ContentResult
        {
            StatusCode = (int)response.StatusCode!,
            Content = error?.Content,
            ContentType = error?.ContentHeaders?.ContentType?.ToString(),
        });
    }

    /// <summary>
    /// Szczegóły czytelnika z ETagiem BFF-a: silny tag z ciała odpowiedzi BFF-a (pierwsze 16 bajtów SHA-256, hex), 304 bez
    /// ciała na pasujące <c>If-None-Match</c> (także <c>W/"…"</c>, lista, <c>*</c>), <c>Cache-Control: private, no-cache</c>
    /// i <c>Vary: Accept-Language, Authorization</c> (experience nie zależy od żądania). Błąd serwisu jak w
    /// <see cref="ToActionResult{T}"/>, bez nagłówków pamięci podręcznej.
    /// </summary>
    public static IActionResult ToActionResultWithETag<T>(this ControllerBase controller, IApiResponse<T> response)
    {
        if (!response.IsSuccessful)
            return controller.ToActionResult(response);

        var json = controller.HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var body = JsonSerializer.SerializeToUtf8Bytes(response.Content, json);
        controller.Response.Headers.CacheControl = "private, no-cache";
        controller.Response.Headers.Vary = "Accept-Language, Authorization";
        var etag = $"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"";
        return new FileContentResult(body, "application/json; charset=utf-8") { EntityTag = new EntityTagHeaderValue(etag) };
    }

    private static IActionResult Relay(ControllerBase controller, IApiResponse response, IActionResult result)
    {
        foreach (var name in RelayedHeaders)
        {
            if (response.Headers?.TryGetValues(name, out var values) == true)
                controller.Response.Headers[name] = values.ToArray();
        }

        if (BffLocation(controller.Request.Path.Value ?? "", response) is { } location)
            controller.Response.Headers.Location = location;

        return result;
    }

    /// <summary>
    /// <c>Location</c> serwisu (np. <c>/v1/editorial/contents/{id}</c>) jako adres BFF-a
    /// (<c>/v1/materials/editorial/contents/{id}</c>): ścieżki żądania BFF-a i serwisu różnią się tylko początkiem
    /// (wspólna końcówka od granicy segmentu), więc początek serwisu zamienia się na początek BFF-a. Adres spoza tego
    /// początku nie wychodzi do klienta.
    /// </summary>
    private static string? BffLocation(string bffPath, IApiResponse response)
    {
        var location = response.Headers?.Location?.OriginalString;
        var servicePath = response.RequestMessage?.RequestUri?.AbsolutePath;
        if (location is null || servicePath is null)
            return null;

        var common = 0;
        while (common < servicePath.Length && common < bffPath.Length && servicePath[^(common + 1)] == bffPath[^(common + 1)])
            common++;
        while (common > 0 && servicePath[^common] != '/')
            common--;

        var servicePrefix = servicePath[..^common];
        return location.StartsWith(servicePrefix + "/", StringComparison.Ordinal) || location == servicePrefix
            ? bffPath[..^common] + location[servicePrefix.Length..]
            : null;
    }
}
