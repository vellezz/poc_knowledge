using System.Net.Http.Headers;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Admin.Bff.Clients.Media;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/media")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
public sealed class MediaController(IMediaApi media) : ControllerBase
{
    public const string UploadClient = "MediaUpload";

    // The registry's largest file (audio, 300 MB) and the room of the multipart envelope; the registry checks each kind's limit.
    private const long UploadBodyLimit = 301L * 1024 * 1024;

    [HttpPost]
    [RequestSizeLimit(UploadBodyLimit)]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upload(
        [FromQuery] Guid? contentId, [FromQuery] Guid? courseId, [FromServices] IHttpClientFactory clients, CancellationToken cancellationToken)
    {
        var folder = new QueryBuilder();
        if (contentId is { } content) folder.Add(nameof(contentId), content.ToString());
        if (courseId is { } course) folder.Add(nameof(courseId), course.ToString());
        return await RelayBodyAsync(clients, HttpMethod.Post, $"v1/media{folder}", cancellationToken);
    }

    /// <summary>Rejestruje wideo; panel wysyła plik na <c>uploadUrl</c> protokołem tus, prosto do Vimeo.</summary>
    [HttpPost("videos")]
    [ProducesResponseType<RegisteredVideo>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> RegisterVideo(
        [FromQuery] Guid? contentId, [FromQuery] Guid? courseId, [FromBody] RegisterVideoRequest body, CancellationToken cancellationToken)
    {
        var video = await media.MediaRegisterVideoAsync(body, contentId, courseId, cancellationToken);
        return Created($"/v1/media/{video.Code}", video);
    }

    [HttpGet]
    [ProducesResponseType<PageOfMediaListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfMediaListItem> List(
        [FromQuery] string? kind, [FromQuery] string? q, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return media.MediaListAsync(kind, q, cursor, limit, cancellationToken);
    }

    /// <summary>Tymczasowe adresy plików do podglądu w panelu.</summary>
    [HttpPost("resolve")]
    [ProducesResponseType<ResolveResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<ResolveResult> Resolve(
        [FromBody] ResolveRequest body, [FromServices] IOptions<PublicAddressOptions> address, CancellationToken cancellationToken)
    {
        var resolved = await media.MediaResolveResolveAsync(body, cancellationToken);
        MediaUrls.MakeAbsolute(resolved, address.Value.PublicBaseUrl ?? new Uri($"{Request.Scheme}://{Request.Host}"));
        return resolved;
    }

    [HttpGet("{code}")]
    [ProducesResponseType<MediaDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<MediaDetail> Get(string code, CancellationToken cancellationToken)
    {
        return media.MediaGetAsync(code, cancellationToken);
    }

    /// <summary>Usuwa plik, którego nie używa żadna wersja mogąca trafić do czytelnika ani żadna osoba; inaczej 409 <c>media_in_use</c>.</summary>
    [HttpDelete("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(
        string code, [FromServices] IMaterialsApi materials, [FromServices] MediaChecks checks, CancellationToken cancellationToken)
    {
        var usages = await materials.EditorialWhereUsedFindAsync("media", code, cancellationToken);
        if (usages.Items.Count > 0)
            return checks.Problem(HttpContext, StatusCodes.Status409Conflict, MediaChecks.MediaInUse, "Plik jest używany.", "usages", usages.Items);
        await media.MediaDeleteAsync(code, cancellationToken);
        return NoContent();
    }

    [HttpPut("{code}/texts/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> PutTexts(string code, string language, [FromBody] MediaTextsRequest body, CancellationToken cancellationToken)
    {
        await media.MediaTextsPutAsync(code, language, body, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{code}/texts/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTexts(string code, string language, CancellationToken cancellationToken)
    {
        await media.MediaTextsDeleteAsync(code, language, cancellationToken);
        return NoContent();
    }

    [HttpPut("{code}/texts/{language}/subtitles")]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> PutSubtitles(
        string code, string language, [FromServices] IHttpClientFactory clients, CancellationToken cancellationToken)
    {
        var path = $"v1/media/{Uri.EscapeDataString(code)}/texts/{Uri.EscapeDataString(language)}/subtitles";
        return await RelayBodyAsync(clients, HttpMethod.Put, path, cancellationToken);
    }

    [HttpDelete("{code}/texts/{language}/subtitles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSubtitles(string code, string language, CancellationToken cancellationToken)
    {
        await media.MediaTextsDeleteSubtitlesAsync(code, language, cancellationToken);
        return NoContent();
    }

    // The multipart body goes on to the registry untouched, as it arrives: the BFF keeps no copy of the file in memory or on
    // disk. The registry's answer (status, Location, body) comes back as it is.
    private async Task<IActionResult> RelayBodyAsync(IHttpClientFactory clients, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path) { Content = new StreamContent(Request.Body) };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(Request.ContentType!); // [Consumes] lets only multipart in
        request.Content.Headers.ContentLength = Request.ContentLength;
        using var response = await clients.CreateClient(UploadClient).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.Headers.Location is { } location)
            Response.Headers.Location = location.ToString();
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = await response.Content.ReadAsStringAsync(cancellationToken),
            ContentType = response.Content.Headers.ContentType?.ToString(),
        };
    }
}
