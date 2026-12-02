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
public sealed class CatalogCoursesController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<CourseSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List([FromQuery] ReaderParameters reader, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPublishedCoursesQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new CourseListQuery(tag, level, ageBand, sort, cursor, limit)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType<ReadingCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get([FromQuery] ReaderParameters reader, string slug, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublishedCourseQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
