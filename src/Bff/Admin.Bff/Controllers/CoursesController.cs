using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>Kursy w panelu redakcyjnym: <c>/v1/materials/editorial/courses</c> → <c>/v1/editorial/courses</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/courses")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class CoursesController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Tworzy kurs.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Create([FromBody] CreateCourseRequest body, CancellationToken cancellationToken)
    {
        var created = await materials.EditorialCoursesCreateAsync(body, cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = created.Id }), created);
    }

    /// <summary>Lista kursów z filtrami (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfCourseListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfCourseListItem> List(
        [FromQuery] string? state, [FromQuery] string? language, [FromQuery] string? q, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialCoursesListAsync(state, language, q, cursor, limit, cancellationToken);
    }

    /// <summary>Szczegóły kursu z wersjami.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CoursesCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<CoursesCourseDetail> Get(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialCoursesGetAsync(id, cancellationToken);
    }

    /// <summary>Usuwa kurs.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialCoursesDeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Dodaje wersję językową kursu; odpowiedź niesie <c>ETag</c> nowej wersji.</summary>
    [HttpPost("{id:guid}/versions")]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> AddVersion(Guid id, [FromBody] CreateCourseVersionRequest body, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialCoursesAddVersionAsync(id, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Created(Url.Action(nameof(CourseVersionsController.Get), "CourseVersions", new { id = response.Content!.Id }), response.Content);
    }
}
