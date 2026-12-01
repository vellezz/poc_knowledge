using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Odpowiedź serwisu przekazana klientowi bez zmian: status, ciało (bajt w bajt — nieznane pola i
/// <c>null</c> zostają) i nagłówki, które coś znaczą dla klienta: <c>Content-Type</c> (<c>application/json</c> albo
/// <c>application/problem+json</c>), <c>Retry-After</c> (503 <c>retry_later</c>, <c>search_unavailable</c>) i
/// <c>WWW-Authenticate</c> (401 serwisu). Ciało jest już wczytane w potoku klienta (<c>ResponseBufferingHandler</c>), więc
/// zapis nie czeka na serwis. Zwalnia odpowiedź serwisu po zapisaniu.
/// </summary>
public sealed class DownstreamResult(HttpResponseMessage response) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        using (response)
        {
            var http = context.HttpContext.Response;
            http.StatusCode = (int)response.StatusCode;
            CopyHeaders(response, http);
            await response.Content.CopyToAsync(http.Body, context.HttpContext.RequestAborted);
        }
    }

    /// <summary>Nagłówki odpowiedzi serwisu, które BFF przekazuje (także w odpowiedziach z ETagiem).</summary>
    public static void CopyHeaders(HttpResponseMessage from, HttpResponse to)
    {
        if (from.Content.Headers.ContentType is { } contentType)
        {
            to.ContentType = contentType.ToString();
        }

        // 204 i 304 nie mają ciała ani Content-Length (Kestrel odrzuca ciało i długość przy 204).
        if (from.StatusCode is not (System.Net.HttpStatusCode.NoContent or System.Net.HttpStatusCode.NotModified)
            && from.Content.Headers.ContentLength is { } length)
        {
            to.ContentLength = length;
        }

        if (from.Headers.TryGetValues("Retry-After", out var retryAfter))
        {
            to.Headers.RetryAfter = retryAfter.ToArray();
        }

        if (from.Headers.TryGetValues("WWW-Authenticate", out var challenge))
        {
            to.Headers.WWWAuthenticate = challenge.ToArray();
        }
    }
}
