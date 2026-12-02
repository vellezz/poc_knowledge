using System.Net.Mime;
using Materials.Api.Http;
using Materials.Api.Requests;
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
public sealed class CatalogContentsController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List([FromQuery] ReaderParameters reader, string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPublishedContentsQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType<ReadingContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get([FromQuery] ReaderParameters reader, string slug, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublishedContentQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpPost("batch")]
    [ProducesResponseType<IReadOnlyList<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Batch([FromQuery] ReaderParameters reader, ContentBatchRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetContentBatchQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), body.Ids, body.Slugs), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{slug}/offline")]
    [ProducesResponseType<OfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Offline([FromQuery] ReaderParameters reader, string slug, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOfflinePackageQuery(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
