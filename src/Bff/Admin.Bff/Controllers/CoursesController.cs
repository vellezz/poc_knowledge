using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/courses")]
public sealed class CoursesController(IMaterialsApi materials) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var created = await materials.EditorialCoursesCreateAsync(cancellationToken);
        return Created(Url.Action(nameof(Get), new { id = created.Id }), created);
    }

    [HttpGet]
    [ProducesResponseType<PageOfCourseListItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfCourseListItem> List(
        [FromQuery] string? state, [FromQuery] string? language, [FromQuery] string? experience, [FromQuery] bool? todo, [FromQuery] string? q, [FromQuery] string? cursor,
        [FromQuery] int? limit, [FromQuery] string? sort, [FromQuery] bool? mine, [FromQuery] bool? deleted, CancellationToken cancellationToken)
    {
        return materials.EditorialCoursesListAsync(state, language, experience, todo, q, cursor, limit, sort, mine, deleted, cancellationToken);
    }

    /// <summary>Ile kursów ma każdy widok listy przy tych samych filtrach.</summary>
    [HttpGet("counts")]
    [ProducesResponseType<CourseCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<CourseCounts> Counts([FromQuery] string? language, [FromQuery] string? experience, [FromQuery] string? q, [FromQuery] bool? mine, CancellationToken cancellationToken)
    {
        return materials.EditorialCoursesCountsAsync(language, experience, q, mine, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<CourseDetail> Get(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialCoursesGetAsync(id, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialCoursesDeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Wyjmuje usunięty kurs z kosza. To, co widzieli czytelnicy, zostaje wycofane do ponownej publikacji.</summary>
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await materials.EditorialCoursesRestoreAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Usuwa z kosza na stałe wskazane kursy albo, gdy żadnych nie wskazano, wszystkie. Materiały kursów zostają.</summary>
    [HttpPost("bin/purge")]
    [ProducesResponseType<PurgedBinResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> PurgeBin([FromBody] PurgeBinRequest body, CancellationToken cancellationToken)
    {
        var purged = await materials.EditorialCoursesPurgeBinAsync(body, cancellationToken);
        return Ok(purged);
    }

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
