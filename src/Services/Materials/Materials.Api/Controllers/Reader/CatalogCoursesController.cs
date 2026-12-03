using System.ComponentModel.DataAnnotations;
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
    public async Task<IResult> List([Required] string? experience, [Required] string? language, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPublishedCoursesQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), new CourseListQuery(tag, level, ageBand, sort, cursor, limit)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType<ReadingCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get([Required] string? experience, [Required] string? language, string slug, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublishedCourseQuery(RequestCodes.Experience(experience), RequestCodes.Language(language), slug), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
