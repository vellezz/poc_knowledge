using System.Net.Mime;
using Materials.Api.Http;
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
public sealed class EditorialContentsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Create(CreateContentRequest body)
    {
        return Send(new CreateContent(body.Slug, body.Type), EditorialResults.CreatedContent);
    }

    [HttpGet]
    [ProducesResponseType<Page<ContentListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List(string? state, string? language, string? q, string? cursor, int? limit)
    {
        return Send(new ListContents(state, language, q, cursor, limit), TypedResults.Ok);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentsContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get(Guid id)
    {
        return Send(new GetContent(id), TypedResults.Ok);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(Guid id)
    {
        return Send(new DeleteContent(id), EditorialResults.NoContent);
    }

    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [RowVersionETag]
    public Task<IResult> AddVersion(Guid id, CreateVersionRequest body)
    {
        return SendThenRead(new CreateVersion(id, RequestCodes.Language(body.Language), body.FromVersionId), versionId => new GetWrittenVersion(versionId), created => EditorialResults.CreatedVersion(Response, created));
    }
}
