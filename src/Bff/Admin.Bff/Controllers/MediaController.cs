using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Admin.Bff.Clients.Media;
using Microsoft.AspNetCore.Mvc;
using Refit;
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
    [RequestFormLimits(MultipartBodyLengthLimit = UploadBodyLimit)]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upload(IFormFile file, [FromKeyedServices(UploadClient)] IMediaApi upload, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var summary = await upload.MediaUploadAsync(new StreamPart(content, file.FileName, file.ContentType), cancellationToken);
        return Created($"/v1/media/{summary.Code}", summary);
    }

    [HttpGet]
    [ProducesResponseType<PageOfMediaListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfMediaListItem> List([FromQuery] string? kind, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return media.MediaListAsync(kind, cursor, limit, cancellationToken);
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
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> PutSubtitles(string code, string language, IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        await media.MediaTextsPutSubtitlesAsync(code, language, new StreamPart(content, file.FileName, file.ContentType), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{code}/texts/{language}/subtitles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSubtitles(string code, string language, CancellationToken cancellationToken)
    {
        await media.MediaTextsDeleteSubtitlesAsync(code, language, cancellationToken);
        return NoContent();
    }
}
