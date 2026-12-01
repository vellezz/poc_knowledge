using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>
/// Opublikowane materiały dla czytelnika (przez BFF): lista, szczegóły z ETagiem, wiele naraz i paczka offline.
/// Experience i język z wymaganych parametrów żądania (<see cref="ReaderParameters"/>).
/// </summary>
[ApiController]
[Route("v1/catalog/contents")]
[Authorize(Policy = Scopes.CatalogRead)]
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
    public Task<IResult> List([FromQuery] ReaderParameters reader, string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
        => Send(new ListPublishedContents(reader.ToContext(User), new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);

    /// <summary>Szczegóły materiału z blokami treści; silny <c>ETag</c>, 304 na pasujące <c>If-None-Match</c>.</summary>
    /// <param name="slug">Slug materiału.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("{slug}")]
    public Task<IResult> Get([FromQuery] ReaderParameters reader, string slug)
        => Send(new GetPublishedContent(reader.ToContext(User), slug), detail => ReaderResponses.WithETag(HttpContext, detail));

    /// <summary>Wiele materiałów naraz, po identyfikatorach albo slugach; niewidoczne są pomijane.</summary>
    /// <param name="body">Identyfikatory albo slugi.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpPost("batch")]
    public Task<IResult> Batch([FromQuery] ReaderParameters reader, ContentBatchRequest body)
        => Send(new GetContentBatch(reader.ToContext(User), body.Ids, body.Slugs), ReaderResponses.Ok);

    /// <summary>Paczka offline: szczegóły materiału i wszystkie pliki do pobrania.</summary>
    /// <param name="slug">Slug materiału.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("{slug}/offline")]
    public Task<IResult> Offline([FromQuery] ReaderParameters reader, string slug)
        => Send(new GetOfflinePackage(reader.ToContext(User), slug), ReaderResponses.Ok);
}
