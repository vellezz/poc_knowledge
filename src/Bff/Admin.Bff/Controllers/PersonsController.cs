using System.Net;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/persons")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class PersonsController(IMaterialsApi materials) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageOfDictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfDictionariesPersonDto> List(
        [FromQuery] string? language, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialPersonsListAsync(language, cursor, limit, cancellationToken);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<DictionariesPersonDto> Get(string code, string language, CancellationToken cancellationToken)
    {
        return materials.EditorialPersonsGetAsync(code, language, cancellationToken);
    }

    [HttpPut("{code}/{language}")]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, string language, [FromBody] PersonInput body, CancellationToken cancellationToken)
    {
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
