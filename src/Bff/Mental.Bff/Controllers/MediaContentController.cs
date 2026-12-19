using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Mental.Bff.Controllers;

/// <summary>Relays the files of a DFS share, which only the media service reaches. Its signed address is the permission, so no token is needed.</summary>
[ApiController]
[Route("v1/media/content")]
[AllowAnonymous]
public sealed class MediaContentController(IHttpClientFactory clients) : ControllerBase
{
    public const string ClientName = "MediaContent";

    private static readonly string[] RequestHeaders = [HeaderNames.Range, HeaderNames.IfRange, HeaderNames.IfNoneMatch, HeaderNames.IfModifiedSince];

    private static readonly string[] ResponseHeaders =
    [
        HeaderNames.ContentType, HeaderNames.ContentLength, HeaderNames.ContentRange, HeaderNames.AcceptRanges, HeaderNames.ContentDisposition,
        HeaderNames.ETag, HeaderNames.LastModified, HeaderNames.CacheControl, HeaderNames.ContentSecurityPolicy, HeaderNames.XContentTypeOptions,
    ];

    /// <summary>Plik pod adresem z listy mediów; obsługuje <c>Range</c>.</summary>
    [HttpGet("{**key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    public async Task<IActionResult> Get(string key)
    {
        return await RelayAsync(HttpMethod.Get);
    }

    /// <summary>Nagłówki pliku bez treści.</summary>
    [HttpHead("{**key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Head(string key)
    {
        return await RelayAsync(HttpMethod.Head);
    }

    // The body streams through and is never held whole; a reader that leaves cancels the read from the service.
    private async Task<IActionResult> RelayAsync(HttpMethod method)
    {
        using var request = new HttpRequestMessage(method, Request.GetEncodedPathAndQuery().TrimStart('/'));
        foreach (var name in RequestHeaders)
        {
            if (Request.Headers.TryGetValue(name, out var values)) request.Headers.TryAddWithoutValidation(name, values.ToArray());
        }

        HttpResponseMessage answer;
        try
        {
            answer = await clients.CreateClient(ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, HttpContext.RequestAborted);
        }
        catch (HttpRequestException)
        {
            return Problem(statusCode: (int)HttpStatusCode.ServiceUnavailable);
        }

        using (answer)
        {
            Response.StatusCode = (int)answer.StatusCode;
            foreach (var name in ResponseHeaders)
            {
                if (answer.Headers.TryGetValues(name, out var values) || answer.Content.Headers.TryGetValues(name, out values))
                    Response.Headers[name] = values.ToArray();
            }

            await answer.Content.CopyToAsync(Response.Body, HttpContext.RequestAborted);
        }

        return new EmptyResult();
    }
}
