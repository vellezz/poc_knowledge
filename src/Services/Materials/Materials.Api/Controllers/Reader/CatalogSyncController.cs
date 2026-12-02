using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

[ApiController]
[Route("v1/catalog/sync")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogSyncController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<SyncResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Sync([FromQuery] ReaderParameters reader, string? since, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SyncContentsQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), since), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
