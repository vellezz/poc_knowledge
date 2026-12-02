using System.Net.Mime;
using Materials.Api.Auth;
using Materials.Api.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Api.Controllers.ClientEvents;

/// <summary>
/// Aktywność użytkownika (przez BFF experience): przyjmuje partię zdarzeń z kolejki telefonu i zwraca wynik każdego
/// zdarzenia. Użytkownik wyłącznie z <c>sub</c> tokenu (<see cref="ActivityUser"/>), experience z wymaganego parametru
/// żądania (<see cref="ExperienceParameter"/>; język nie jest potrzebny).
/// </summary>
[ApiController]
[Route("v1/me/events")]
[Authorize(Policy = Scopes.Activity)]
[ActivityUserRequest]
public sealed class MeEventsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Limit ciała żądania partii (200 zdarzeń mieści się z dużym zapasem).</summary>
    public const long MaxBodyBytes = 1024 * 1024;

    /// <summary>Zapisuje partię zdarzeń; zdarzenie powtórzone albo odrzucone ma swój wynik, partia nie przerywa się.</summary>
    /// <param name="parameters">Experience żądania (wymagane; bez języka).</param>
    /// <param name="body">Partia zdarzeń.</param>
    [HttpPost]
    [BodySizeLimit(MaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public Task<IResult> Ingest([FromQuery] ExperienceParameter parameters, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EventsRequest? body)
        => Send(EventsRequest.ToCommand(body, ActivityUser.Of(HttpContext), parameters.CheckedExperience()), results => ReaderResponses.Ok(new EventsResponse(results)));
}
