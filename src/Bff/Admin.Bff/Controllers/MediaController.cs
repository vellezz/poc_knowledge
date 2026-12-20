using System.Globalization;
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

    private const string UnusedView = "unused";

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
        [FromQuery] Guid? contentId, [FromQuery] Guid? courseId, [FromQuery] int? durationSeconds, [FromServices] IHttpClientFactory clients,
        CancellationToken cancellationToken)
    {
        var query = new QueryBuilder();
        if (contentId is { } content) query.Add(nameof(contentId), content.ToString());
        if (courseId is { } course) query.Add(nameof(courseId), course.ToString());
        if (durationSeconds is { } duration) query.Add(nameof(durationSeconds), duration.ToString(CultureInfo.InvariantCulture));
        return await RelayBodyAsync(clients, HttpMethod.Post, $"v1/media{query}", cancellationToken);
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

    /// <summary>Lista plików. <c>view</c>: <c>all</c>, <c>undescribed</c>, <c>unused</c>, <c>preparing</c>, <c>expired</c> (po terminie praw), <c>bin</c> (kosz); <c>sort</c>: <c>newest</c>, <c>oldest</c>, <c>name</c>, <c>largest</c>; <c>contentId</c>: tylko pliki tego materiału; <c>label</c>: tylko z tą etykietą.</summary>
    [HttpGet]
    [ProducesResponseType<PageOfMediaListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<PageOfMediaListItem> List(
        [FromQuery] string? kind, [FromQuery] string? q, [FromQuery] string? view, [FromQuery] string? sort, [FromQuery] string? language,
        [FromQuery] long? sizeBytes, [FromQuery] Guid? contentId, [FromQuery] string? label, [FromQuery] string? cursor, [FromQuery] int? limit,
        [FromServices] IMaterialsApi materials, CancellationToken cancellationToken)
    {
        var search = new SearchMediaRequest
        {
            Kind = kind, Q = q, View = view, Sort = sort, Language = language, SizeBytes = sizeBytes, Label = label, Cursor = cursor, Limit = limit,
            Codes = contentId is null ? null : await UsedAsync(materials, contentId, cancellationToken),
            UsedCodes = view == UnusedView ? await UsedAsync(materials, null, cancellationToken) : null,
        };
        return await media.MediaSearchAsync(search, cancellationToken);
    }

    /// <summary>Liczba plików w każdym widoku listy przy tych samych filtrach.</summary>
    [HttpGet("counts")]
    [ProducesResponseType<MediaCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<MediaCounts> Count(
        [FromQuery] string? kind, [FromQuery] string? q, [FromQuery] string? language, [FromQuery] Guid? contentId, [FromQuery] string? label,
        [FromServices] IMaterialsApi materials, CancellationToken cancellationToken)
    {
        var search = new CountMediaRequest
        {
            Kind = kind, Q = q, Language = language, Label = label,
            Codes = contentId is null ? null : await UsedAsync(materials, contentId, cancellationToken),
            UsedCodes = await UsedAsync(materials, null, cancellationToken),
        };
        return await media.MediaCountAsync(search, cancellationToken);
    }

    /// <summary>Etykiety w użyciu z liczbą plików.</summary>
    [HttpGet("labels")]
    [ProducesResponseType<ICollection<MediaLabelCount>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ICollection<MediaLabelCount>> Labels(CancellationToken cancellationToken)
    {
        return media.MediaLabelsAsync(cancellationToken);
    }

    /// <summary>Dodaje etykiety wszystkim wskazanym plikom i zdejmuje inne; albo wszystkim, albo żadnemu.</summary>
    [HttpPost("labels")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> ChangeLabels([FromBody] ChangeLabelsRequest body, CancellationToken cancellationToken)
    {
        await media.MediaChangeLabelsAsync(body, cancellationToken);
        return NoContent();
    }

    /// <summary>Tymczasowe adresy plików do podglądu w panelu; z <c>withBin</c> także plików z kosza.</summary>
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

    /// <summary>Zmienia nazwę pliku; rozszerzenie zostaje.</summary>
    [HttpPut("{code}/name")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Rename(string code, [FromBody] RenameMediaRequest body, CancellationToken cancellationToken)
    {
        await media.MediaRenameAsync(code, body, cancellationToken);
        return NoContent();
    }

    /// <summary>Autor, źródło, licencja i ostatni dzień praw do pliku; puste pole czyści wartość.</summary>
    [HttpPut("{code}/rights")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> SetRights(string code, [FromBody] MediaRightsRequest body, CancellationToken cancellationToken)
    {
        await media.MediaSetRightsAsync(code, body, cancellationToken);
        return NoContent();
    }

    /// <summary>Punkt obrazu, który ma zostać widoczny po przycięciu (ułamki szerokości i wysokości); bez liczb punkt znika.</summary>
    [HttpPut("{code}/focal-point")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> SetFocalPoint(string code, [FromBody] FocalPointRequest body, CancellationToken cancellationToken)
    {
        await media.MediaSetFocalPointAsync(code, body, cancellationToken);
        return NoContent();
    }

    /// <summary>Przywraca wcześniejszą wersję pliku; obecna staje się wersją.</summary>
    [HttpPost("{code}/versions/{versionId:guid}/restore")]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<MediaSummary> RestoreVersion(string code, Guid versionId, CancellationToken cancellationToken)
    {
        return media.MediaRestoreVersionAsync(code, versionId, cancellationToken);
    }

    /// <summary>Zastępuje plik innym tego samego rodzaju wszędzie, gdzie go użyto; teksty zostają, a dotychczasowy plik zostaje jako wcześniejsza wersja. Filmu nie można zastąpić.</summary>
    [HttpPut("{code}/file")]
    [RequestSizeLimit(UploadBodyLimit)]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Replace(
        string code, [FromQuery] int? durationSeconds, [FromServices] IHttpClientFactory clients, CancellationToken cancellationToken)
    {
        var query = new QueryBuilder();
        if (durationSeconds is { } duration) query.Add(nameof(durationSeconds), duration.ToString(CultureInfo.InvariantCulture));
        return await RelayBodyAsync(clients, HttpMethod.Put, $"v1/media/{Uri.EscapeDataString(code)}/file{query}", cancellationToken);
    }

    /// <summary>Przenosi do kosza plik, którego nie używa żadna wersja mogąca trafić do czytelnika ani żadna osoba; inaczej 409 <c>media_in_use</c>.</summary>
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

    /// <summary>Przywraca plik z kosza.</summary>
    [HttpPost("bin/{code}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restore(string code, CancellationToken cancellationToken)
    {
        await media.MediaRestoreAsync(code, cancellationToken);
        return NoContent();
    }

    /// <summary>Usuwa plik z kosza na zawsze, razem z wcześniejszymi wersjami.</summary>
    [HttpDelete("bin/{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Purge(string code, CancellationToken cancellationToken)
    {
        await media.MediaPurgeAsync(code, cancellationToken);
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

    // Only the materials service knows what uses a file: the files of one content, or of everything.
    private static async Task<ICollection<string>> UsedAsync(IMaterialsApi materials, Guid? contentId, CancellationToken cancellationToken)
    {
        var used = await materials.EditorialWhereUsedFindUsedMediaAsync(null, contentId, cancellationToken);
        return used.Items;
    }

    // The multipart body goes on to the registry untouched, as it arrives: the BFF keeps no copy of the file in memory or on
    // disk. The registry's answer (status, Location, Retry-After, body) comes back as it is.
    private async Task<IActionResult> RelayBodyAsync(IHttpClientFactory clients, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path) { Content = new StreamContent(Request.Body) };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(Request.ContentType!); // [Consumes] lets only multipart in
        request.Content.Headers.ContentLength = Request.ContentLength;
        using var response = await clients.CreateClient(UploadClient).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.Headers.Location is { } location)
            Response.Headers.Location = location.ToString();
        // A registry that asks to come back later says when; the panel waits that long.
        if (response.Headers.TryGetValues("Retry-After", out var retryAfter))
            Response.Headers.RetryAfter = retryAfter.ToArray();
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = await response.Content.ReadAsStringAsync(cancellationToken),
            ContentType = response.Content.Headers.ContentType?.ToString(),
        };
    }
}
