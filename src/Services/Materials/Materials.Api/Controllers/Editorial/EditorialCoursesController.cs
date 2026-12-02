using System.Net.Mime;
using Materials.Api.Filters;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.Courses.DeleteCourse;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Features.CourseVersions.CreateCourseVersion;
using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/courses")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialCoursesController(ISender sender) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Create(CreateCourseRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateCourseCommand(body.Slug), cancellationToken);
        if (!result.TryGetValue(out var id, out var failure)) return Problem(failure);
        return TypedResults.Created($"/v1/editorial/courses/{id}", new CreatedResponse(id));
    }

    [HttpGet]
    [ProducesResponseType<Page<CourseListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? state, string? language, string? q, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCoursesQuery(state, language, q, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CoursesCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCourseQuery(id), cancellationToken);
        if (!result.TryGetValue(out var course, out var failure)) return Problem(failure);
        return TypedResults.Ok(course);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteCourseCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [RowVersionETag]
    public async Task<IResult> AddVersion(Guid id, CreateCourseVersionRequest body, CancellationToken cancellationToken)
    {
        var created = await sender.Send(new CreateCourseVersionCommand(id, RequestCodes.Language(body.Language), body.FromVersionId), cancellationToken);
        if (!created.TryGetValue(out var versionId, out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenCourseVersionQuery(versionId), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Created($"/v1/editorial/course-versions/{version.Id}", new VersionCreatedResponse(version.Id, version.VersionNo, version.RowVersion));
    }
}
