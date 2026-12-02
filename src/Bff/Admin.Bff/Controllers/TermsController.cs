using System.Net;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>Słownik pojęć: <c>/v1/materials/editorial/terms</c> → <c>/v1/editorial/terms</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/terms")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class TermsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Lista pojęć (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfDictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfDictionariesTermDto> List(
        [FromQuery] string? language, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialTermsListAsync(language, cursor, limit, cancellationToken);
    }

    /// <summary>Pojęcie w języku.</summary>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<DictionariesTermDto> Get(string code, string language, CancellationToken cancellationToken)
    {
        return materials.EditorialTermsGetAsync(code, language, cancellationToken);
    }

    /// <summary>Tworzy (201) albo zmienia (200) pojęcie w języku.</summary>
    [HttpPut("{code}/{language}")]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, string language, [FromBody] TermInput body, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialTermsUpsertAsync(code, language, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        return response.StatusCode == HttpStatusCode.Created ? Created(Request.Path.Value, response.Content) : Ok(response.Content);
    }

    /// <summary>Usuwa pojęcie w języku.</summary>
    [HttpDelete("{code}/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        await materials.EditorialTermsDeleteAsync(code, language, cancellationToken);
        return NoContent();
    }
}
