using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetContentBatch;
using Materials.Application.Features.Reading.GetOfflinePackage;
using Materials.Application.Features.Reading.GetPublishedContent;
using Materials.Application.Features.Reading.ListPublishedContents;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

[ApiController]
[Route("v1/catalog/contents")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogContentsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List([FromQuery] ReaderParameters reader, string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
    {
        return Send(new ListPublishedContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType<ReadingContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get([FromQuery] ReaderParameters reader, string slug)
    {
        return Send(new GetPublishedContent(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);
    }

    [HttpPost("batch")]
    [ProducesResponseType<IReadOnlyList<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Batch([FromQuery] ReaderParameters reader, ContentBatchRequest body)
    {
        return Send(new GetContentBatch(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), body.Ids, body.Slugs), ReaderResponses.Ok);
    }

    [HttpGet("{slug}/offline")]
    [ProducesResponseType<OfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Offline([FromQuery] ReaderParameters reader, string slug)
    {
        return Send(new GetOfflinePackage(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);
    }
}
