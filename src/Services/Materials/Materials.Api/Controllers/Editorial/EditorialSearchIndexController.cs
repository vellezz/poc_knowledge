using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Search.ReindexSearch;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/search")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialSearchIndexController(ISender sender) : ApiControllerBase
{
    [HttpPost("reindex")]
    [Authorize(Policy = MaterialsScopes.SearchReindex)]
    [ProducesResponseType<ReindexResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Reindex(string? language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReindexSearchCommand(RequestCodes.Language(language)), cancellationToken);
        if (!result.TryGetValue(out var reindexed, out var failure)) return Problem(failure);
        return TypedResults.Ok(reindexed);
    }
}
