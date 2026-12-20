using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Reading.FindUsedMedia;
using Materials.Application.Features.Reading.FindWhereUsed;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[Route("v1/editorial/where-used")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialWhereUsedController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<ItemList<WhereUsedItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Find(string? kind, string? code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindWhereUsedQuery(kind, code), cancellationToken);
        if (!result.TryGetValue(out var items, out var failure)) return Problem(failure);
        return TypedResults.Ok(items);
    }

    /// <summary>Używane pliki: spośród <c>codes</c> (do 100) albo wszystkie; z <c>contentId</c> tylko te z jednego materiału.</summary>
    [HttpGet("media")]
    [ProducesResponseType<ItemList<string>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> FindUsedMedia([FromQuery] string[]? codes, [FromQuery] Guid? contentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindUsedMediaQuery(codes, contentId), cancellationToken);
        if (!result.TryGetValue(out var items, out var failure)) return Problem(failure);
        return TypedResults.Ok(items);
    }
}
