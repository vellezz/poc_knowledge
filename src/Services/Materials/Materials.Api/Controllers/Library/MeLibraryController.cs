using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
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

namespace Materials.Api.Controllers.Library;

[ApiController]
[Route("v1/me")]
[Authorize(Policy = MaterialsScopes.Activity)]
public sealed class MeLibraryController(ISender sender) : ApiControllerBase
{
    [HttpGet("favorites")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Favorites([Required] string? experience, [Required] string? language, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyFavoritesQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("history")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> History([Required] string? experience, [Required] string? language, string? status, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyHistoryQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), status, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("continue")]
    [ProducesResponseType<MyContentList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Continue([Required] string? experience, [Required] string? language, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyContinueQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> ContentState([Required] string? experience, [Required] string? language, Guid contentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyContentStateQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), contentId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("courses")]
    [ProducesResponseType<MyCourseList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Courses([Required] string? experience, [Required] string? language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyCoursesQuery(RequestCodes.Experience(experience), RequestCodes.Language(language)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Course([Required] string? experience, [Required] string? language, Guid courseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyCourseQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), courseId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
