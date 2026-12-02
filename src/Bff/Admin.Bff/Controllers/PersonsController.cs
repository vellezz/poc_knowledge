using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

/// <summary>Słownik osób: <c>/v1/materials/editorial/persons</c> → <c>/v1/editorial/persons</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/persons")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class PersonsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Lista osób (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfDictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> List(
        [FromQuery] string? language, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialPersonsListAsync(language, cursor, limit, cancellationToken));

    /// <summary>Osoba w języku.</summary>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Get(string code, string language, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialPersonsGetAsync(code, language, cancellationToken));

    /// <summary>Tworzy (201) albo zmienia (200) osobę w języku.</summary>
    [HttpPut("{code}/{language}")]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, string language, [FromBody] PersonInput body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialPersonsUpsertAsync(code, language, body, cancellationToken));

    /// <summary>Usuwa osobę w języku.</summary>
    [HttpDelete("{code}/{language}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, string language, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialPersonsDeleteAsync(code, language, cancellationToken));
}
