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
public sealed class CatalogSyncController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<SyncResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Sync([FromQuery] ReaderParameters reader, string? since)
    {
        return Send(new SyncContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), since), ReaderResponses.Ok);
    }
}
