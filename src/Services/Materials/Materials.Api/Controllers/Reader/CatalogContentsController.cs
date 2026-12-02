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

/// <summary>
/// Opublikowane materiały dla czytelnika (przez BFF): lista, szczegóły, wiele naraz i paczka offline.
/// Experience i język z wymaganych parametrów żądania (<see cref="ReaderParameters"/>).
/// </summary>
[ApiController]
[Route("v1/catalog/contents")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogContentsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista opublikowanych materiałów widocznych dla experience i języka żądania (stronicowanie kursorem).</summary>
    /// <param name="type">Typ materiału.</param>
    /// <param name="tag">Kod tagu.</param>
    /// <param name="level">Poziom.</param>
    /// <param name="ageBand">Przedział wieku.</param>
    /// <param name="sort">Kolejność: <c>newest</c>, <c>title</c> albo <c>popular</c>.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List([FromQuery] ReaderParameters reader, string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
        => Send(new ListPublishedContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);

    /// <summary>Szczegóły materiału z blokami treści.</summary>
    /// <param name="slug">Slug materiału.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("{slug}")]
    [ProducesResponseType<ContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Get([FromQuery] ReaderParameters reader, string slug)
        => Send(new GetPublishedContent(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);

    /// <summary>Wiele materiałów naraz, po identyfikatorach albo slugach; niewidoczne są pomijane.</summary>
    /// <param name="body">Identyfikatory albo slugi.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpPost("batch")]
    [ProducesResponseType<IReadOnlyList<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public Task<IResult> Batch([FromQuery] ReaderParameters reader, ContentBatchRequest body)
        => Send(new GetContentBatch(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), body.Ids, body.Slugs), ReaderResponses.Ok);

    /// <summary>Paczka offline: szczegóły materiału i wszystkie pliki do pobrania.</summary>
    /// <param name="slug">Slug materiału.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("{slug}/offline")]
    [ProducesResponseType<OfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Offline([FromQuery] ReaderParameters reader, string slug)
        => Send(new GetOfflinePackage(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);
}
