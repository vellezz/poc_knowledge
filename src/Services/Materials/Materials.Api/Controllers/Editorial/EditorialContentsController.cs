using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Features.Contents;
using Materials.Application.Features.Contents.CountContents;
using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.Contents.DeleteContent;
using Materials.Application.Features.Contents.GetContent;
using Materials.Application.Features.Contents.ListContents;
using Materials.Application.Features.ContentVersions.CreateVersion;
using Materials.Application.Paging;
using Materials.Application.Features.Contents.RestoreContent;
using Materials.Application.Features.Bin.PurgeBin;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[Route("v1/editorial/contents")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialContentsController(ISender sender) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Create(CreateContentRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateContentCommand(body.Type), cancellationToken);
        if (!result.TryGetValue(out var id, out var failure)) return Problem(failure);
        return TypedResults.Created(Url.Action(nameof(Get), new { id }), new CreatedResponse(id));
    }

    [HttpGet]
    [ProducesResponseType<Page<ContentListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(
        string? state, string? language, string? type, string? experience, string? tag, bool? stale, bool? reviewOverdue, bool? todo, string? q, string? cursor, int? limit,
        string? sort, bool? mine, bool? deleted, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListContentsQuery(state, language, type, experience, tag, stale, reviewOverdue, todo, q, cursor, limit, sort, mine, deleted), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("counts")]
    [ProducesResponseType<ContentCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Counts(
        string? language, string? type, string? experience, string? tag, bool? stale, bool? reviewOverdue, string? q, bool? mine, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CountContentsQuery(language, type, experience, tag, stale, reviewOverdue, q, mine), cancellationToken);
        if (!result.TryGetValue(out var counts, out var failure)) return Problem(failure);
        return TypedResults.Ok(counts);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetContentQuery(id), cancellationToken);
        if (!result.TryGetValue(out var content, out var failure)) return Problem(failure);
        return TypedResults.Ok(content);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteContentCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RestoreContentCommand(id), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    [HttpPost("bin/purge")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType<PurgedBinResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> PurgeBin(PurgeBinRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PurgeContentsCommand(body.Ids), cancellationToken);
        if (!result.TryGetValue(out var purged, out var failure)) return Problem(failure);
        return TypedResults.Ok(new PurgedBinResponse(purged.Removed, purged.Kept, purged.Courses));
    }

    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> AddVersion(Guid id, CreateVersionRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateVersionCommand(id, body.Language, body.FromVersionId), cancellationToken);
        if (!result.TryGetValue(out var version, out var failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Created(Url.Action(nameof(EditorialVersionsController.Get), "EditorialVersions", new { id = version.Id }), new VersionCreatedResponse(version.Id, version.VersionNo, version.RowVersion));
    }
}
