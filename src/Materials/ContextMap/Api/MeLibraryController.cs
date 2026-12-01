using Materials.Catalog.Api;
using Materials.ContextMap.Features.MyCourses;
using Materials.ContextMap.Features.MyLibrary;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.ContextMap.Api;

/// <summary>
/// Odczyty aktywności użytkownika (przez BFF experience): ulubione, historia, „kontynuuj”, stan materiału i kursy.
/// Token czytelnika z <c>sub</c> (<see cref="ActivityUser"/>: 403 bez jednego experience, 401 bez <c>sub</c>) i język
/// z <c>Accept-Language</c> (<see cref="RequestContext"/>); każda pozycja przechodzi przez widoczność Katalogu.
/// </summary>
[ApiController]
[Route("v1/me")]
[Authorize(Policy = Policies.Reader)]
[ActivityUserRequest]
[ReaderRequest]
public sealed class MeLibraryController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Ulubione, od najnowszego dodania (stronicowanie kursorem).</summary>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet("favorites")]
    public Task<IResult> Favorites(string? cursor, int? limit)
        => Send(new GetMyFavorites(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId, cursor, limit), ReaderResponses.Ok);

    /// <summary>Historia, od najnowszej aktywności (stronicowanie kursorem).</summary>
    /// <param name="status">Filtr: <c>started</c> albo <c>completed</c>; brak to oba.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet("history")]
    public Task<IResult> History(string? status, string? cursor, int? limit)
        => Send(new GetMyHistory(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId, status, cursor, limit), ReaderResponses.Ok);

    /// <summary>„Kontynuuj”: rozpoczęte, nieukończone materiały, od najnowszej aktywności; bez kursora.</summary>
    /// <param name="limit">Liczba pozycji.</param>
    [HttpGet("continue")]
    public Task<IResult> Continue(int? limit)
        => Send(new GetMyContinue(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId, limit), ReaderResponses.Ok);

    /// <summary>Stan materiału użytkownika.</summary>
    /// <param name="contentId">Identyfikator materiału.</param>
    [HttpGet("contents/{contentId:guid}/state")]
    public Task<IResult> ContentState(Guid contentId)
        => Send(new GetMyContentState(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId, contentId), ReaderResponses.Ok);

    /// <summary>Kursy użytkownika z postępem, od najnowszego zapisu.</summary>
    [HttpGet("courses")]
    public Task<IResult> Courses()
        => Send(new GetMyCourses(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId), ReaderResponses.Ok);

    /// <summary>Kurs użytkownika z postępem; brak zapisu albo kurs niewidoczny to 404.</summary>
    /// <param name="courseId">Identyfikator kursu.</param>
    [HttpGet("courses/{courseId:guid}")]
    public Task<IResult> Course(Guid courseId)
        => Send(new GetMyCourse(RequestContext.Of(HttpContext), ActivityUser.Of(HttpContext).UserId, courseId), ReaderResponses.Ok);
}
