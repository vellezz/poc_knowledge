using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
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
public sealed class EditorialVersionsController(ISender sender) : ApiControllerBase
{
    public const long SaveBodyLimit = 2 * 1024 * 1024;

    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetVersionQuery(id), cancellationToken);
        if (!result.TryGetValue(out var version, out var failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(version);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [RequestSizeLimit(SaveBodyLimit)]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Save(
        Guid id, SaveVersionInput input, [FromHeader(Name = "If-Match")][Required] string? ifMatch, CancellationToken cancellationToken)
    {
        if (!IfMatch.TryParse(ifMatch, out var rowVersion, out var invalid)) return invalid;
        var saved = await sender.Send(new SaveVersionCommand(id, rowVersion, input), cancellationToken);
        if (saved.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Ok(new SavedVersionResponse(version.RowVersion, version.BodyMarkdown, version.IsStale));
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Submit(Guid id, WorkflowRequest body, CancellationToken cancellationToken)
    {
        var submitted = await sender.Send(new SubmitVersionForReviewCommand(id, body.Comment), cancellationToken);
        if (submitted.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Approve(Guid id, WorkflowRequest body, CancellationToken cancellationToken)
    {
        var approved = await sender.Send(new ApproveVersionCommand(id, body.Comment), cancellationToken);
        if (approved.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Reject(Guid id, RejectVersionRequest body, CancellationToken cancellationToken)
    {
        var rejected = await sender.Send(new RejectVersionCommand(id, body.Comment), cancellationToken);
        if (rejected.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpPost("{id:guid}/send-back")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> SendBack(Guid id, WorkflowRequest body, CancellationToken cancellationToken)
    {
        var sentBack = await sender.Send(new SendVersionBackToDraftCommand(id, body.Comment), cancellationToken);
        if (sentBack.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Publish(Guid id, WorkflowRequest body, CancellationToken cancellationToken)
    {
        var published = await sender.Send(new PublishVersionCommand(id, body.Comment), cancellationToken);
        if (published.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Withdraw(Guid id, WorkflowRequest body, CancellationToken cancellationToken)
    {
        var withdrawn = await sender.Send(new WithdrawVersionCommand(id, body.Comment), cancellationToken);
        if (withdrawn.TryGetFailure(out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(id), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowLogQuery(id), cancellationToken);
        if (!result.TryGetValue(out var items, out var failure)) return Problem(failure);
        return TypedResults.Ok(new ItemList<WorkflowLogItem>(items));
    }

    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Compare(Guid? left, Guid? right, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompareVersionsQuery(left, right), cancellationToken);
        if (!result.TryGetValue(out var comparison, out var failure)) return Problem(failure);
        return TypedResults.Ok(comparison);
    }
}
