using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Reading.FindWhereUsed;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/where-used")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialWhereUsedController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<ItemList<WhereUsedItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Find(string? kind, string? code)
    {
        return Send(new FindWhereUsed(kind, code), EditorialResults.Items);
    }
}
