using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Activity.Api;

/// <summary>
/// Aktywność użytkownika (przez BFF experience): przyjmuje partię zdarzeń z kolejki telefonu i zwraca wynik każdego
/// zdarzenia. Token czytelnika z <c>sub</c> (<see cref="ActivityUser"/>).
/// </summary>
[ApiController]
[Route("v1/me/events")]
[Authorize(Policy = Policies.Reader)]
[ActivityUserRequest]
public sealed class MeEventsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Limit ciała żądania partii (200 zdarzeń mieści się z dużym zapasem).</summary>
    public const long MaxBodyBytes = 1024 * 1024;

    /// <summary>Zapisuje partię zdarzeń; zdarzenie powtórzone albo odrzucone ma swój wynik, partia nie przerywa się.</summary>
    /// <param name="body">Partia zdarzeń.</param>
    [HttpPost]
    [BodySizeLimit(MaxBodyBytes)]
    public Task<IResult> Ingest([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EventsRequest? body)
        => Send(EventsRequest.ToCommand(body, ActivityUser.Of(HttpContext)), results => ReaderResponses.Ok(new EventsResponse(results)));
}
