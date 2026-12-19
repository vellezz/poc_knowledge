using System.Net;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/persons")]
public sealed class PersonsController(IMaterialsApi materials) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageOfPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfPersonDto> List(
        [FromQuery] string? language, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialPersonsListAsync(language, cursor, limit, cancellationToken);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<PersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<PersonDto> Get(string code, string language, CancellationToken cancellationToken)
    {
        return materials.EditorialPersonsGetAsync(code, language, cancellationToken);
    }

    [HttpPut("{code}/{language}")]
    [ProducesResponseType<PersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<PersonDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(
        string code, string language, [FromBody] PersonInput body, [FromServices] MediaChecks checks, CancellationToken cancellationToken)
    {
        var missing = (await checks.CheckAsync([body.PhotoMediaCode], cancellationToken)).Missing;
        if (missing.Count > 0)
            return checks.Problem(HttpContext, StatusCodes.Status422UnprocessableEntity, MediaChecks.MissingMedia, "Zdjęcia nie ma w rejestrze.", "codes", missing);
        var response = await materials.EditorialPersonsUpsertAsync(code, language, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        return response.StatusCode == HttpStatusCode.Created ? Created(Request.Path.Value, response.Content) : Ok(response.Content);
    }

    [HttpDelete("{code}/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        await materials.EditorialPersonsDeleteAsync(code, language, cancellationToken);
        return NoContent();
    }
}
