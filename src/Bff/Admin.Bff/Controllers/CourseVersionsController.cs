using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/course-versions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
public sealed class CourseVersionsController(IMaterialsApi materials) : ControllerBase
{
    private const string Publish = "publish";

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseVersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialCourseVersionsGetAsync(id, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<SavedCourseVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Save(
        Guid id, [FromBody] SaveCourseVersionInput body, [FromHeader(Name = "If-Match")] string ifMatch,
        CancellationToken cancellationToken)
    {
        var response = await materials.EditorialCourseVersionsSaveAsync(id, body, ifMatch, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Discard(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialCourseVersionsDiscardAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Nowy kurs, którego pierwszy szkic jest kopią tej wersji razem z lekcjami.</summary>
    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType<DuplicatedCourse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken cancellationToken)
    {
        var duplicate = await materials.EditorialCourseVersionsDuplicateAsync(id, cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = duplicate.VersionId }), duplicate);
    }

    [HttpPost("{id:guid}/confirm-translation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> ConfirmTranslation(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialCourseVersionsConfirmTranslationAsync(id, cancellationToken);
        return NoContent();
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
            var version = await materials.EditorialCourseVersionsGetAsync(id, cancellationToken);
            await version.EnsureSuccessStatusCodeAsync();
            if (await checks.RefusePublicationAsync(HttpContext, version.Content!.MediaCodes, cancellationToken) is { } refusal) return refusal;
        }

        return Ok(await materials.EditorialCourseVersionsTransitionAsync(id, body, cancellationToken));
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemListOfWorkflowLogItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfWorkflowLogItem> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialCourseVersionsWorkflowLogAsync(id, cancellationToken);
    }
}
