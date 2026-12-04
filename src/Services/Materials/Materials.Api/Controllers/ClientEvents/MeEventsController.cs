using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Features.Library.ClientEvents.IngestClientEvents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.ClientEvents;

[Route("v1/me/events")]
[Authorize(Policy = MaterialsScopes.Activity)]
public sealed class MeEventsController(ISender sender) : ApiControllerBase
{
    public const long MaxBodyBytes = 1024 * 1024;

    [HttpPost]
    [RequestSizeLimit(MaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Ingest(
        [Required] string? experience, EventsRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new IngestClientEventsCommand(experience, body.Events?.Select(ToInput).ToList()), cancellationToken);
        if (!result.TryGetValue(out var results, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(new EventsResponse(results));
    }

    private static ClientEventInput? ToInput(EventRequest? e)
    {
        if (e is null) return null;
        return new ClientEventInput(e.ClientEventId, e.Type, e.OccurredAt,
            e.ContentId, e.VersionId, e.ProgressPercent, e.Position, e.TimeSpentSecDelta,
            e.BlockId, e.ItemId, e.Done, e.Rating,
            e.CourseId, e.CourseVersionId, e.LessonId);
    }
}
