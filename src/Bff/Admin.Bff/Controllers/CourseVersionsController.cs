using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>
/// Wersje kursów: <c>/v1/materials/editorial/course-versions</c> → <c>/v1/editorial/course-versions</c> serwisu.
/// <c>ETag</c> odczytu i zapisu oraz <c>If-Match</c> zapisu przechodzą bez zmian.
/// </summary>
[ApiController]
[Route("v1/materials/editorial/course-versions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class CourseVersionsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Wersja kursu z modułami; <c>ETag</c> to jej <c>rowVersion</c>.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseVersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialCourseVersionsGetAsync(id, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    /// <summary>Zapisuje szkic wersji kursu; <c>If-Match</c> z ostatniego <c>ETag</c>.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<SavedCourseVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Save(
        Guid id, [FromBody] SaveCourseVersionCommand body, [FromHeader(Name = "If-Match")] string ifMatch,
        CancellationToken cancellationToken)
    {
        var response = await materials.EditorialCourseVersionsSaveAsync(id, body, ifMatch, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    /// <summary>Przejście obiegu wersji kursu.</summary>
    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Transition(Guid id, [FromBody] TransitionRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialCourseVersionsTransitionAsync(id, body, cancellationToken);
    }

    /// <summary>Dziennik obiegu wersji kursu.</summary>
    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemListOfWorkflowLogItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfWorkflowLogItem> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialCourseVersionsWorkflowLogAsync(id, cancellationToken);
    }
}
