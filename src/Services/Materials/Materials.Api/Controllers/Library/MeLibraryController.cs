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
    public async Task<IResult> Favorites([FromQuery] ReaderParameters reader, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyFavoritesQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("history")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> History([FromQuery] ReaderParameters reader, string? status, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyHistoryQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), status, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("continue")]
    [ProducesResponseType<MyContentList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Continue([FromQuery] ReaderParameters reader, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyContinueQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), limit), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> ContentState([FromQuery] ReaderParameters reader, Guid contentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyContentStateQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), contentId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("courses")]
    [ProducesResponseType<MyCourseList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Courses([FromQuery] ReaderParameters reader, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyCoursesQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Course([FromQuery] ReaderParameters reader, Guid courseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyCourseQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), courseId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
