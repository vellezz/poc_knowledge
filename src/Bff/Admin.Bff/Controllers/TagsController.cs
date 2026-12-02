using System.Net;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>Słownik tagów: <c>/v1/materials/editorial/tags</c> → <c>/v1/editorial/tags</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/tags")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class TagsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Lista tagów (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfDictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfDictionariesTagDto> List(
        [FromQuery] string? language, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialTagsListAsync(language, cursor, limit, cancellationToken);
    }

    /// <summary>Tag w języku.</summary>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<DictionariesTagDto> Get(string code, string language, CancellationToken cancellationToken)
    {
        return materials.EditorialTagsGetAsync(code, language, cancellationToken);
    }

    /// <summary>Tworzy (201) albo zmienia (200) tag w języku.</summary>
    [HttpPut("{code}/{language}")]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, string language, [FromBody] TagInput body, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialTagsUpsertAsync(code, language, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        return response.StatusCode == HttpStatusCode.Created ? Created(Request.Path.Value, response.Content) : Ok(response.Content);
    }

    /// <summary>Usuwa tag w języku.</summary>
    [HttpDelete("{code}/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        await materials.EditorialTagsDeleteAsync(code, language, cancellationToken);
        return NoContent();
    }
}
