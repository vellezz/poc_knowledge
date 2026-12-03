using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;
using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.CourseVersions.TransitionCourseVersion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/course-versions")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialCourseVersionsController(ISender sender) : ApiControllerBase
{
    public const long SaveBodyLimit = 256 * 1024;

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseVersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCourseVersionQuery(id), cancellationToken);
        if (!result.TryGetValue(out var version, out var failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(version);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [RequestSizeLimit(SaveBodyLimit)]
    [ProducesResponseType<SavedCourseVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Save(
        Guid id, SaveCourseVersionInput input, [FromHeader(Name = "If-Match")][Required] string? ifMatch, CancellationToken cancellationToken)
    {
        if (!IfMatch.TryParse(ifMatch, out var rowVersion, out var invalid)) return invalid;
        var saved = await sender.Send(new SaveCourseVersionCommand(id, rowVersion, input), cancellationToken);
        if (saved.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenCourseVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(new SavedCourseVersionResponse(version.RowVersion, version.IsStale));
    }

    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Transition(Guid id, TransitionRequest body, CancellationToken cancellationToken)
    {
        var transitioned = await sender.Send(new TransitionCourseVersionCommand(id, body.To, body.Comment), cancellationToken);
        if (transitioned.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenCourseVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCourseWorkflowLogQuery(id), cancellationToken);
        if (!result.TryGetValue(out var items, out var failure)) return Problem(failure);
        return TypedResults.Ok(new ItemList<WorkflowLogItem>(items));
    }
}
