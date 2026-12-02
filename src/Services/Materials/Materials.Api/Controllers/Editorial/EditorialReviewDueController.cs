using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/review-due")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialReviewDueController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<ReviewDueItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? before, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListReviewDueQuery(before, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }
}
