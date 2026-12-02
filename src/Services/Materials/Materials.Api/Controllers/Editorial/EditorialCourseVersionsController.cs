using System.Net.Mime;
using Materials.Api.Http;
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
public sealed class EditorialCourseVersionsController(ISender sender) : ApiControllerBase(sender)
{
    public const long SaveBodyLimit = 256 * 1024;

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseVersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [RowVersionETag]
    public Task<IResult> Get(Guid id)
    {
        return Send(new GetCourseVersion(id), version => EditorialResults.CourseVersion(Response, version));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [BodySizeLimit(SaveBodyLimit)]
    [RequiresIfMatch]
    [ProducesResponseType<SavedCourseVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status428PreconditionRequired)]
    [RowVersionETag]
    public Task<IResult> Save(Guid id, SaveCourseVersionCommand command)
    {
        return SendThenRead(new SaveCourseVersion(id, IfMatch.RowVersion(HttpContext), command), new GetWrittenCourseVersion(id),
            saved => EditorialResults.SavedCourseVersion(Response, saved));
    }

    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Transition(Guid id, TransitionRequest body)
    {
        return SendThenRead(new TransitionCourseVersion(id, body.To, body.Comment), new GetWrittenCourseVersion(id), EditorialResults.Transitioned);
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> WorkflowLog(Guid id)
    {
        return Send(new GetCourseWorkflowLog(id), EditorialResults.Items);
    }
}
