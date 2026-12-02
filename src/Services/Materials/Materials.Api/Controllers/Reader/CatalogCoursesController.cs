using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Application.Features.Reading.ListPublishedCourses;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

[ApiController]
[Route("v1/catalog/courses")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogCoursesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<Page<CourseSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List([FromQuery] ReaderParameters reader, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
    {
        return Send(new ListPublishedCourses(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new CourseListQuery(tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType<ReadingCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get([FromQuery] ReaderParameters reader, string slug)
    {
        return Send(new GetPublishedCourse(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);
    }
}
