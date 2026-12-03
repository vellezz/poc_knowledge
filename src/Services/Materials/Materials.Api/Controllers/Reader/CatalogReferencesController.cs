using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindReferencingContents;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

[ApiController]
[Route("v1/catalog/references")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogReferencesController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Find([Required] string? experience, [Required] string? language, string? kind, string? code, string? role, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindReferencingContentsQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), kind, code, role, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
