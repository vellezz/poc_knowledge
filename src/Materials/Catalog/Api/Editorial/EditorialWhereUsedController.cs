using System.Net.Mime;
using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Redakcja (wycofywanie quizu, medium): wszystkie wersje używające kodu, w dowolnym stanie, języku i experience.</summary>
[ApiController]
[Route("v1/editorial/where-used")]
[Authorize(Policy = Scopes.ContentRead)]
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
