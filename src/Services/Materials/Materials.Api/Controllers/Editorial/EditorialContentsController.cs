using System.Net.Mime;
using Materials.Api.Filters;
using Materials.Api.Http;
using Materials.Api.Requests;
using Materials.Api.Responses;
using Materials.Application;
using Materials.Application.Features.Contents;
using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.Contents.DeleteContent;
using Materials.Application.Features.Contents.GetContent;
using Materials.Application.Features.Contents.ListContents;
using Materials.Application.Features.ContentVersions.CreateVersion;
using Materials.Application.Features.ContentVersions.GetWrittenVersion;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/contents")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialContentsController(ISender sender) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Create(CreateContentRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateContentCommand(body.Slug, body.Type), cancellationToken);
        if (!result.TryGetValue(out var id, out var failure)) return Problem(failure);
        return TypedResults.Created($"/v1/editorial/contents/{id}", new CreatedResponse(id));
    }

    [HttpGet]
    [ProducesResponseType<Page<ContentListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? state, string? language, string? q, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListContentsQuery(state, language, q, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentsContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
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

    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [RowVersionETag]
    public async Task<IResult> AddVersion(Guid id, CreateVersionRequest body, CancellationToken cancellationToken)
    {
        var created = await sender.Send(new CreateVersionCommand(id, RequestCodes.Language(body.Language), body.FromVersionId), cancellationToken);
        if (!created.TryGetValue(out var versionId, out var failure)) return Problem(failure);
        var written = await sender.Send(new GetWrittenVersionQuery(versionId), cancellationToken);
        if (!written.TryGetValue(out var version, out failure)) return Problem(failure);
        Response.Headers.ETag = $"\"{version.RowVersion}\"";
        return TypedResults.Created($"/v1/editorial/versions/{version.Id}", new VersionCreatedResponse(version.Id, version.VersionNo, version.RowVersion));
    }
}
