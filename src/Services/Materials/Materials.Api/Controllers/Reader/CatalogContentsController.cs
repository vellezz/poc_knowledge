using System.ComponentModel.DataAnnotations;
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

[Route("v1/catalog/contents")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogContentsController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List([Required] string? experience, [Required] string? language, string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPublishedContentsQuery(experience, language, new ContentListFilter(type, tag, level, ageBand, sort, cursor, limit)), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{contentId:guid}")]
    [ProducesResponseType<ReadingContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get([Required] string? experience, [Required] string? language, Guid contentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPublishedContentQuery(experience, language, contentId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpPost("batch")]
    [ProducesResponseType<IReadOnlyList<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Batch([Required] string? experience, [Required] string? language, ContentBatchRequest body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetContentBatchQuery(experience, language, body.Ids), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }

    [HttpGet("{contentId:guid}/offline")]
    [ProducesResponseType<OfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Offline([Required] string? experience, [Required] string? language, Guid contentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOfflinePackageQuery(experience, language, contentId), cancellationToken);
        if (!result.TryGetValue(out var value, out var failure)) return Problem(failure);
        return ReaderResponses.Ok(value);
    }
}
