using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>
/// Opublikowane materiały dla czytelnika (przez BFF): lista, szczegóły z ETagiem, wiele naraz i paczka offline.
/// Token z claimem <c>experience</c>, język z <c>Accept-Language</c> (<see cref="RequestContext"/>).
/// </summary>
[ApiController]
[Route("v1/catalog/contents")]
[Authorize(Policy = Policies.Reader)]
[ReaderRequest]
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
    [HttpGet]
    public Task<IResult> List(string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
        => Send(new ListPublishedContents(RequestContext.Of(HttpContext), new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);

    /// <summary>Szczegóły materiału z blokami treści; silny <c>ETag</c>, 304 na pasujące <c>If-None-Match</c>.</summary>
    /// <param name="slug">Slug materiału.</param>
    [HttpGet("{slug}")]
    public Task<IResult> Get(string slug)
        => Send(new GetPublishedContent(RequestContext.Of(HttpContext), slug), detail => ReaderResponses.WithETag(HttpContext, detail));

    /// <summary>Wiele materiałów naraz, po identyfikatorach albo slugach; niewidoczne są pomijane.</summary>
    /// <param name="body">Identyfikatory albo slugi.</param>
    [HttpPost("batch")]
    public Task<IResult> Batch(ContentBatchRequest body)
        => Send(new GetContentBatch(RequestContext.Of(HttpContext), body.Ids, body.Slugs), ReaderResponses.Ok);

    /// <summary>Paczka offline: szczegóły materiału i wszystkie pliki do pobrania.</summary>
    /// <param name="slug">Slug materiału.</param>
    [HttpGet("{slug}/offline")]
    public Task<IResult> Offline(string slug)
        => Send(new GetOfflinePackage(RequestContext.Of(HttpContext), slug), ReaderResponses.Ok);
}
