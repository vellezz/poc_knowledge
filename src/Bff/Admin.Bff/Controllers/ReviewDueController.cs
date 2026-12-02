using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

/// <summary>Materiały do przeglądu: <c>/v1/materials/editorial/review-due</c> → <c>/v1/editorial/review-due</c> serwisu.</summary>
[ApiController]
[Route("v1/materials/editorial/review-due")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class ReviewDueController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Wersje z terminem przeglądu przed podaną datą (stronicowanie kursorem).</summary>
    [HttpGet]
    [ProducesResponseType<PageOfReviewDueItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> List(
        [FromQuery] string? before, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialReviewDueListAsync(before, cursor, limit, cancellationToken));
}
