using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>Materiały w panelu redakcyjnym: <c>/v1/materials/editorial/contents</c> → <c>/v1/editorial/contents</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/contents")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class ContentsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Tworzy materiał.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Create([FromBody] CreateContentRequest body, CancellationToken cancellationToken)
    {
        var created = await materials.EditorialContentsCreateAsync(body, cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = created.Id }), created);
    }

    /// <summary>Lista materiałów z filtrami (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfContentListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfContentListItem> List(
        [FromQuery] string? state, [FromQuery] string? language, [FromQuery] string? q, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialContentsListAsync(state, language, q, cursor, limit, cancellationToken);
    }

    /// <summary>Szczegóły materiału z wersjami.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentsContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<ContentsContentDetail> Get(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialContentsGetAsync(id, cancellationToken);
    }

    /// <summary>Usuwa materiał.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialContentsDeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Dodaje wersję językową materiału; odpowiedź niesie <c>ETag</c> nowej wersji.</summary>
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
