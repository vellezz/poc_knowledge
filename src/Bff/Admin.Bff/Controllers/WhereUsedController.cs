using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

/// <summary>Gdzie użyto kodu: <c>/v1/materials/editorial/where-used</c> → <c>/v1/editorial/where-used</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/where-used")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class WhereUsedController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Materiały i kursy, które odwołują się do kodu.</summary>
    [HttpGet]
    [ProducesResponseType<ItemListOfWhereUsedItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Find([FromQuery] string? kind, [FromQuery] string? code, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialWhereUsedFindAsync(kind, code, cancellationToken));
}
