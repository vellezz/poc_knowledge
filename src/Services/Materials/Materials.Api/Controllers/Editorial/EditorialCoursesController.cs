using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.Courses.DeleteCourse;
using Materials.Application.Features.Courses.RestoreCourse;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses.CountCourses;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Features.CourseVersions.CreateCourseVersion;
using Materials.Application.Paging;
using Materials.Application.Features.Bin.PurgeBin;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[Route("v1/editorial/courses")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialCoursesController(ISender sender) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Create(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateCourseCommand(), cancellationToken);
        if (!result.TryGetValue(out var id, out var failure)) return Problem(failure);
        return TypedResults.Created(Url.Action(nameof(Get), new { id }), new CreatedResponse(id));
    }

    [HttpGet]
    [ProducesResponseType<Page<CourseListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(
        string? state, string? language, string? experience, bool? todo, string? q, string? cursor, int? limit, string? sort, bool? mine, bool? deleted,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCoursesQuery(state, language, experience, todo, q, cursor, limit, sort, mine, deleted), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("counts")]
    [ProducesResponseType<CourseCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Counts(string? language, string? experience, string? q, bool? mine, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CountCoursesQuery(language, experience, q, mine), cancellationToken);
        if (!result.TryGetValue(out var counts, out var failure)) return Problem(failure);
        return TypedResults.Ok(counts);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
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

    [HttpPost("{id:guid}/restore")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RestoreCourseCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("bin/purge")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType<PurgedBinResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> PurgeBin(PurgeBinRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PurgeCoursesCommand(body.Ids), cancellationToken);
        if (!result.TryGetValue(out var purged, out var failure)) return Problem(failure);
        return TypedResults.Ok(new PurgedBinResponse(purged.Removed, 0, []));
    }

    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> AddVersion(Guid id, CreateCourseVersionRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateCourseVersionCommand(id, body.Language, body.FromVersionId), cancellationToken);
        if (!result.TryGetValue(out var version, out var failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Created(Url.Action(nameof(EditorialCourseVersionsController.Get), "EditorialCourseVersions", new { id = version.Id }), new VersionCreatedResponse(version.Id, version.VersionNo, version.RowVersion));
    }
}
