using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Odpowiedź serwisu przekazana klientowi bez zmian: status, ciało (strumieniowo, bajt w bajt — nieznane pola i
/// <c>null</c> zostają) i nagłówki, które coś znaczą dla klienta: <c>Content-Type</c> (<c>application/json</c> albo
/// <c>application/problem+json</c>) i <c>Retry-After</c> (503 <c>retry_later</c>, <c>search_unavailable</c>). Zwalnia
/// odpowiedź serwisu po zapisaniu.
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

        if (from.Content.Headers.ContentLength is { } length)
        {
            to.ContentLength = length;
        }

        if (from.Headers.TryGetValues("Retry-After", out var retryAfter))
        {
            to.Headers.RetryAfter = retryAfter.ToArray();
        }
    }
}
