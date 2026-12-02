using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/review-due")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class ReviewDueController(IMaterialsApi materials) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageOfReviewDueItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfReviewDueItem> List(
        [FromQuery] string? before, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.EditorialReviewDueListAsync(before, cursor, limit, cancellationToken);
    }
}
