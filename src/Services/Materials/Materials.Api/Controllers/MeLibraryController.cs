using System.Net.Mime;
using Materials.Api.Auth;
using Materials.Api.Http;
using Materials.Application.Features.Library.MyCourses;
using Materials.Application.Features.Library.MyCourses.GetMyCourse;
using Materials.Application.Features.Library.MyCourses.GetMyCourses;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyContentState;
using Materials.Application.Features.Library.MyLibrary.GetMyContinue;
using Materials.Application.Features.Library.MyLibrary.GetMyFavorites;
using Materials.Application.Features.Library.MyLibrary.GetMyHistory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers;

/// <summary>
/// Odczyty aktywności użytkownika (przez BFF experience): ulubione, historia, „kontynuuj”, stan materiału i kursy.
/// Użytkownik wyłącznie z <c>sub</c> tokenu (<see cref="ActivityUser"/>: 401 bez <c>sub</c>), experience i język z wymaganych
/// parametrów żądania (<see cref="ReaderParameters"/>); każda pozycja przechodzi przez widoczność Katalogu.
/// </summary>
[ApiController]
[Route("v1/me")]
[Authorize(Policy = Scopes.Activity)]
[ActivityUserRequest]
public sealed class MeLibraryController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Ulubione, od najnowszego dodania (stronicowanie kursorem).</summary>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("favorites")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Favorites([FromQuery] ReaderParameters reader, string? cursor, int? limit)
        => Send(new GetMyFavorites(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId, cursor, limit), ReaderResponses.Ok);

    /// <summary>Historia, od najnowszej aktywności (stronicowanie kursorem).</summary>
    /// <param name="status">Filtr: <c>started</c> albo <c>completed</c>; brak to oba.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("history")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> History([FromQuery] ReaderParameters reader, string? status, string? cursor, int? limit)
        => Send(new GetMyHistory(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId, status, cursor, limit), ReaderResponses.Ok);

    /// <summary>„Kontynuuj”: rozpoczęte, nieukończone materiały, od najnowszej aktywności; bez kursora.</summary>
    /// <param name="limit">Liczba pozycji.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("continue")]
    [ProducesResponseType<MyContentList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Continue([FromQuery] ReaderParameters reader, int? limit)
        => Send(new GetMyContinue(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId, limit), ReaderResponses.Ok);

    /// <summary>Stan materiału użytkownika.</summary>
    /// <param name="contentId">Identyfikator materiału.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> ContentState([FromQuery] ReaderParameters reader, Guid contentId)
        => Send(new GetMyContentState(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId, contentId), ReaderResponses.Ok);

    /// <summary>Kursy użytkownika z postępem, od najnowszego zapisu.</summary>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("courses")]
    [ProducesResponseType<MyCourseList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Courses([FromQuery] ReaderParameters reader)
        => Send(new GetMyCourses(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId), ReaderResponses.Ok);

    /// <summary>Kurs użytkownika z postępem; brak zapisu albo kurs niewidoczny to 404.</summary>
    /// <param name="courseId">Identyfikator kursu.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Course([FromQuery] ReaderParameters reader, Guid courseId)
        => Send(new GetMyCourse(reader.ToContext(User), ActivityUser.Of(HttpContext).UserId, courseId), ReaderResponses.Ok);
}
