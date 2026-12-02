using System.Net.Mime;
using Materials.Api.Filters;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Api.Controllers.ClientEvents;

[ApiController]
[Route("v1/me/events")]
[Authorize(Policy = MaterialsScopes.Activity)]
public sealed class MeEventsController(ISender sender) : ApiControllerBase
{
    public const long MaxBodyBytes = 1024 * 1024;

    [HttpPost]
    [BodySizeLimit(MaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Ingest(
        [FromQuery] ExperienceParameter parameters, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EventsRequest? body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(EventsRequest.ToCommand(body, parameters.Experience), cancellationToken);
        if (!result.TryGetValue(out var results, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(new EventsResponse(results));
    }
}
