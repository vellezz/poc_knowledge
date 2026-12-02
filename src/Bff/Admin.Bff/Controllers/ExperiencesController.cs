using System.Net;
using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

/// <summary>Słownik experience: <c>/v1/materials/editorial/experiences</c> → <c>/v1/editorial/experiences</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/experiences")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class ExperiencesController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Wszystkie experience.</summary>
    [HttpGet]
    [ProducesResponseType<ItemListOfExperienceDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfExperienceDto> List(CancellationToken cancellationToken)
    {
        return materials.EditorialExperiencesListAsync(cancellationToken);
    }

    /// <summary>Tworzy (201) albo zmienia (200) experience.</summary>
    [HttpPut("{code}")]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Upsert(string code, [FromBody] ExperienceInput body, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialExperiencesUpsertAsync(code, body, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        return response.StatusCode == HttpStatusCode.Created ? Created(Request.Path.Value, response.Content) : Ok(response.Content);
    }

    /// <summary>Usuwa experience.</summary>
    [HttpDelete("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Delete(string code, CancellationToken cancellationToken)
    {
        await materials.EditorialExperiencesDeleteAsync(code, cancellationToken);
        return NoContent();
    }
}
