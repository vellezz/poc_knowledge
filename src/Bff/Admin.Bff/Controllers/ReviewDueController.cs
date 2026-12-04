using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/review-due")]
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
