using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Search.SearchContents;
using Materials.Application.Features.Search.SuggestContents;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

[Route("v1/catalog/search")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogSearchController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<SearchItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Search([Required] string? experience, [Required] string? language, string? q, string? kind, string? type, string? tag, string? level, string? ageBand, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchContentsQuery(experience, language, q, kind, type, tag, level, ageBand, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("suggest")]
    [ProducesResponseType<IReadOnlyList<Suggestion>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Suggest([Required] string? experience, [Required] string? language, string? q, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuggestContentsQuery(experience, language, q), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
