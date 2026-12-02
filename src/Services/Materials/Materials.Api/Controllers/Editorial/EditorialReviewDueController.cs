using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: opublikowane wersje, którym mija termin przeglądu merytorycznego.</summary>
[ApiController]
[Route("v1/editorial/review-due")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialReviewDueController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Wersje z terminem przeglądu przed datą (stronicowanie kursorem).</summary>
    /// <param name="before">Data graniczna (<c>yyyy-MM-dd</c>).</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<ReviewDueItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List(string? before, string? cursor, int? limit)
        => Send(new ListReviewDue(before, cursor, limit), TypedResults.Ok);
}
