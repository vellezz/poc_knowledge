using System.ComponentModel.DataAnnotations;
using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Application.Features.ContentVersions.ConfirmTranslation;
using Materials.Application.Features.ContentVersions.DiscardVersion;
using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.ContentVersions.TransitionVersion;
using Materials.Application.Features.Contents.DuplicateContent;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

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
        var result = await sender.Send(new SaveVersionCommand(id, rowVersion, input), cancellationToken);
        if (!result.TryGetValue(out var saved, out var failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{saved.Version.RowVersion}\"";
        return TypedResults.Ok(new SavedVersionResponse(saved.Version.RowVersion, saved.BodyMarkdown, saved.IsStale));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Discard(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DiscardVersionCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("{id:guid}/confirm-translation")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> ConfirmTranslation(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ConfirmTranslationCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("{id:guid}/duplicate")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<DuplicatedContent>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Duplicate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DuplicateContentCommand(id), cancellationToken);
        if (!result.TryGetValue(out var duplicate, out var failure)) return Problem(failure);
        return TypedResults.Created(Url.Action(nameof(Get), new { id = duplicate.VersionId }), duplicate);
    }

    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Transition(Guid id, TransitionRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TransitionVersionCommand(id, body.Action, body.Comment, body.PublishAt), cancellationToken);
        if (!result.TryGetValue(out var version, out var failure)) return Problem(failure);
        return TypedResults.Ok(new TransitionResult(version.Id, version.State, version.PublishedAt, version.RowVersion));
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowLogQuery(id), cancellationToken);
        if (!result.TryGetValue(out var items, out var failure)) return Problem(failure);
        return TypedResults.Ok(items);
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
