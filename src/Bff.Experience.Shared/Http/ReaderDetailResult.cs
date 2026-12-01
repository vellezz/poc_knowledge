using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Szczegóły materiału albo kursu z <see cref="ReaderETag"/>: 200 z ciałem serwisu (bajt w bajt) i ETagiem tego ciała
/// albo 304 bez ciała, gdy <c>If-None-Match</c> pasuje. Odpowiedź serwisu inna niż 200 (problem) przechodzi bez zmian
/// i bez nagłówków pamięci podręcznej.
/// </summary>
public sealed class ReaderDetailResult(HttpResponseMessage response) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        if (response.StatusCode != HttpStatusCode.OK)
        {
            await new DownstreamResult(response).ExecuteResultAsync(context);
            return;
        }

        using (response)
        {
            var aborted = context.HttpContext.RequestAborted;
            var body = await response.Content.ReadAsByteArrayAsync(aborted);
            var etag = ReaderETag.Compute(body);

            var http = context.HttpContext.Response;
            http.Headers.ETag = etag;
            http.Headers.CacheControl = ReaderETag.CacheControl;
            http.Headers.Vary = ReaderETag.Vary;

            if (ReaderETag.Matches(context.HttpContext.Request.Headers.IfNoneMatch, etag))
            {
                http.StatusCode = StatusCodes.Status304NotModified;
                return;
            }

            http.StatusCode = StatusCodes.Status200OK;
            DownstreamResult.CopyHeaders(response, http);
            http.ContentLength = body.Length;
            await http.Body.WriteAsync(body, aborted);
        }
    }
}
