using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/versions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
public sealed class VersionsController(IMaterialsApi materials) : ControllerBase
{
    private const string Publish = "publish";

    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialVersionsGetAsync(id, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Save(
        Guid id, [FromBody] SaveVersionInput body, [FromHeader(Name = "If-Match")] string ifMatch,
        CancellationToken cancellationToken)
    {
        var response = await materials.EditorialVersionsSaveAsync(id, body, ifMatch, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Discard(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialVersionsDiscardAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/confirm-translation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> ConfirmTranslation(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialVersionsConfirmTranslationAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType<DuplicatedContent>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken cancellationToken)
    {
        var duplicate = await materials.EditorialVersionsDuplicateAsync(id, cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = duplicate.VersionId }), duplicate);
    }

    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Transition(
        Guid id, [FromBody] TransitionRequest body, [FromServices] MediaChecks checks, CancellationToken cancellationToken)
    {
        if (body.Action == Publish)
        {
            var version = await materials.EditorialVersionsGetAsync(id, cancellationToken);
            await version.EnsureSuccessStatusCodeAsync();
            if (await checks.RefusePublicationAsync(HttpContext, version.Content!.MediaCodes, cancellationToken) is { } refusal) return refusal;
        }

        return Ok(await materials.EditorialVersionsTransitionAsync(id, body, cancellationToken));
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemListOfWorkflowLogItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfWorkflowLogItem> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsWorkflowLogAsync(id, cancellationToken);
    }

    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<VersionComparison> Compare([FromQuery] Guid? left, [FromQuery] Guid? right, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsCompareAsync(left, right, cancellationToken);
    }
}
