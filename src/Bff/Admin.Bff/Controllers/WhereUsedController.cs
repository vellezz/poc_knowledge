using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

[ApiController]
[Route("v1/materials/editorial/where-used")]
public sealed class WhereUsedController(IMaterialsApi materials) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ItemListOfWhereUsedItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfWhereUsedItem> Find([FromQuery] string? kind, [FromQuery] string? code, CancellationToken cancellationToken)
    {
        return materials.EditorialWhereUsedFindAsync(kind, code, cancellationToken);
    }

    [HttpGet("media")]
    [ProducesResponseType<ItemListOfstring>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfstring> FindUsedMedia([FromQuery] string[]? codes, [FromQuery] Guid? contentId, CancellationToken cancellationToken)
    {
        return materials.EditorialWhereUsedFindUsedMediaAsync(codes, contentId, cancellationToken);
    }
}
