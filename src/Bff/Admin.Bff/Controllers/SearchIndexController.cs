using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/search")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class SearchIndexController(IMaterialsApi materials) : ControllerBase
{
    [HttpPost("reindex")]
    [ProducesResponseType<ReindexResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ReindexResult> Reindex([FromQuery] string? language, CancellationToken cancellationToken)
    {
        return materials.EditorialSearchIndexReindexAsync(language, cancellationToken);
    }
}
