using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Api.Controllers.ClientEvents;

[ApiController]
[Route("v1/me/events")]
[Authorize(Policy = MaterialsScopes.Activity)]
public sealed class MeEventsController(ISender sender) : ApiControllerBase(sender)
{
    public const long MaxBodyBytes = 1024 * 1024;

    [HttpPost]
    [BodySizeLimit(MaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    public Task<IResult> Ingest([FromQuery] ExperienceParameter parameters, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EventsRequest? body)
    {
        return Send(EventsRequest.ToCommand(body, parameters.Experience), results => ReaderResponses.Ok(new EventsResponse(results)));
    }
}
