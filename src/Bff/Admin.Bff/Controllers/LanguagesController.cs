using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

/// <summary>Słownik języków: <c>/v1/materials/editorial/languages</c> → <c>/v1/editorial/languages</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/languages")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class LanguagesController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Wszystkie języki.</summary>
    [HttpGet]
    [ProducesResponseType<ItemListOfLanguageDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialLanguagesListAsync(cancellationToken));

    /// <summary>Tworzy (201) albo zmienia (200) język.</summary>
    [HttpPut("{code}")]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, [FromBody] LanguageInput body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialLanguagesUpsertAsync(code, body, cancellationToken));

    /// <summary>Usuwa język.</summary>
    [HttpDelete("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialLanguagesDeleteAsync(code, cancellationToken));
}
