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

namespace Materials.Api.Controllers;

[ApiController]
[Route("v1/me")]
[Authorize(Policy = MaterialsScopes.Activity)]
public sealed class MeLibraryController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet("favorites")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Favorites([FromQuery] ReaderParameters reader, string? cursor, int? limit)
    {
        return Send(new GetMyFavorites(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), cursor, limit), ReaderResponses.Ok);
    }

    [HttpGet("history")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> History([FromQuery] ReaderParameters reader, string? status, string? cursor, int? limit)
    {
        return Send(new GetMyHistory(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), status, cursor, limit), ReaderResponses.Ok);
    }

    [HttpGet("continue")]
    [ProducesResponseType<MyContentList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Continue([FromQuery] ReaderParameters reader, int? limit)
    {
        return Send(new GetMyContinue(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), limit), ReaderResponses.Ok);
    }

    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> ContentState([FromQuery] ReaderParameters reader, Guid contentId)
    {
        return Send(new GetMyContentState(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), contentId), ReaderResponses.Ok);
    }

    [HttpGet("courses")]
    [ProducesResponseType<MyCourseList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Courses([FromQuery] ReaderParameters reader)
    {
        return Send(new GetMyCourses(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language)), ReaderResponses.Ok);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Course([FromQuery] ReaderParameters reader, Guid courseId)
    {
        return Send(new GetMyCourse(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), courseId), ReaderResponses.Ok);
    }
}
