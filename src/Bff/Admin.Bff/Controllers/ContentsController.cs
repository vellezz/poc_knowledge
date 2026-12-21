using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/contents")]
public sealed class ContentsController(IMaterialsApi materials) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Create([FromBody] CreateContentRequest body, CancellationToken cancellationToken)
    {
        var created = await materials.EditorialContentsCreateAsync(body, cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = created.Id }), created);
    }

    /// <summary>Lista materiałów. <c>sort</c>: <c>updated</c> (ostatnio zmieniane, domyślnie), <c>updated_asc</c>, <c>title</c>, <c>title_desc</c>, <c>review</c> (najbliższy termin recenzji).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfContentListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfContentListItem> List(
        [FromQuery] string? state, [FromQuery] string? language, [FromQuery] string? type, [FromQuery] string? experience, [FromQuery] string? tag,
        [FromQuery] bool? stale, [FromQuery] bool? reviewOverdue, [FromQuery] bool? todo, [FromQuery] string? q, [FromQuery] string? cursor,
        [FromQuery] int? limit, [FromQuery] string? sort, [FromQuery] bool? mine, [FromQuery] bool? deleted, CancellationToken cancellationToken)
    {
        return materials.EditorialContentsListAsync(state, language, type, experience, tag, stale, reviewOverdue, todo, q, cursor, limit, sort, mine, deleted, cancellationToken);
    }

    /// <summary>Ile materiałów ma każdy widok listy przy tych samych filtrach.</summary>
    [HttpGet("counts")]
    [ProducesResponseType<ContentCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ContentCounts> Counts(
        [FromQuery] string? language, [FromQuery] string? type, [FromQuery] string? experience, [FromQuery] string? tag,
        [FromQuery] bool? stale, [FromQuery] bool? reviewOverdue, [FromQuery] string? q, [FromQuery] bool? mine, CancellationToken cancellationToken)
    {
        return materials.EditorialContentsCountsAsync(language, type, experience, tag, stale, reviewOverdue, q, mine, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<ContentDetail> Get(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialContentsGetAsync(id, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialContentsDeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Wyjmuje usunięty materiał z kosza. To, co widzieli czytelnicy, zostaje wycofane do ponownej publikacji.</summary>
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialContentsRestoreAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Usuwa z kosza na stałe wskazane materiały albo, gdy żadnych nie wskazano, wszystkie. Materiał, który jest lekcją kursu (także kursu z kosza), zostaje.</summary>
    [HttpPost("bin/purge")]
    [ProducesResponseType<PurgedBinResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> PurgeBin([FromBody] PurgeBinRequest body, CancellationToken cancellationToken)
    {
        var purged = await materials.EditorialContentsPurgeBinAsync(body, cancellationToken);
        return Ok(purged);
    }

    [HttpPost("{id:guid}/versions")]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> AddVersion(Guid id, [FromBody] CreateVersionRequest body, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialContentsAddVersionAsync(id, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Created(Url.Action(nameof(VersionsController.Get), "Versions", new { id = response.Content!.Id }), response.Content);
    }
}
