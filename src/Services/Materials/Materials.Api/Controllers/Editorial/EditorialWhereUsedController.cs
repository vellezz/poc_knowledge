using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Reading.FindWhereUsed;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja (wycofywanie quizu, medium): wszystkie wersje używające kodu, w dowolnym stanie, języku i experience.</summary>
[ApiController]
[Route("v1/editorial/where-used")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialWhereUsedController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Wersje używające kodu w kopercie <c>{ items }</c>.</summary>
    /// <param name="kind">Rodzaj odwołania (np. <c>quiz</c>, <c>media</c>, <c>term</c>, <c>content</c>).</param>
    /// <param name="code">Kod.</param>
    [HttpGet]
    [ProducesResponseType<ItemList<WhereUsedItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Find(string? kind, string? code)
        => Send(new FindWhereUsed(kind, code), EditorialResults.Items);
}
