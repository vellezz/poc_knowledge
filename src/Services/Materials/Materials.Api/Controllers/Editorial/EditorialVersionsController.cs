using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.ContentVersions.ApproveVersion;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Application.Features.ContentVersions.GetWrittenVersion;
using Materials.Application.Features.ContentVersions.PublishVersion;
using Materials.Application.Features.ContentVersions.RejectVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.ContentVersions.SendVersionBackToDraft;
using Materials.Application.Features.ContentVersions.SubmitVersionForReview;
using Materials.Application.Features.ContentVersions.WithdrawVersion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/versions")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialVersionsController(ISender sender) : ApiControllerBase(sender)
{
    public const long SaveBodyLimit = 2 * 1024 * 1024;

    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [RowVersionETag]
    public Task<IResult> Get(Guid id)
    {
        return Send(new GetVersion(id), version => EditorialResults.Version(Response, version));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [BodySizeLimit(SaveBodyLimit)]
    [RequiresIfMatch]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status428PreconditionRequired)]
    [RowVersionETag]
    public Task<IResult> Save(Guid id, SaveVersionCommand command)
    {
        return SendThenRead(new SaveVersion(id, IfMatch.RowVersion(HttpContext), command), new GetWrittenVersion(id), saved => EditorialResults.SavedVersion(Response, saved));
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Submit(Guid id, WorkflowRequest body)
    {
        return SendThenRead(new SubmitVersionForReview(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Approve(Guid id, WorkflowRequest body)
    {
        return SendThenRead(new ApproveVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Reject(Guid id, RejectVersionRequest body)
    {
        return SendThenRead(new RejectVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpPost("{id:guid}/send-back")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> SendBack(Guid id, WorkflowRequest body)
    {
        return SendThenRead(new SendVersionBackToDraft(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Publish(Guid id, WorkflowRequest body)
    {
        return SendThenRead(new PublishVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Withdraw(Guid id, WorkflowRequest body)
    {
        return SendThenRead(new WithdrawVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> WorkflowLog(Guid id)
    {
        return Send(new GetWorkflowLog(id), EditorialResults.Items);
    }

    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Compare(Guid? left, Guid? right)
    {
        return Send(new CompareVersions(left, right), TypedResults.Ok);
    }
}
