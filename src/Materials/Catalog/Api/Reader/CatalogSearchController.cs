using Materials.Catalog.Application.Features.Search;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>Wyszukiwanie materiałów dla czytelnika: experience z tokenu, język z <c>Accept-Language</c>, nigdy z parametrów.</summary>
[ApiController]
[Route("v1/catalog/search")]
[Authorize(Policy = Policies.Reader)]
[ReaderRequest]
public sealed class CatalogSearchController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Wyszukiwanie pełnotekstowe z filtrami (stronicowanie kursorem).</summary>
    /// <param name="q">Tekst zapytania.</param>
    /// <param name="type">Typ materiału.</param>
    /// <param name="tag">Kod tagu.</param>
    /// <param name="level">Poziom.</param>
    /// <param name="ageBand">Przedział wieku.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    public Task<IResult> Search(string? q, string? type, string? tag, string? level, string? ageBand, string? cursor, int? limit)
        => Send(new SearchContents(RequestContext.Of(HttpContext), q, type, tag, level, ageBand, cursor, limit), ReaderResponses.Ok);

    /// <summary>Podpowiedzi tytułów dla wpisywanego tekstu.</summary>
    /// <param name="q">Wpisywany tekst.</param>
    [HttpGet("suggest")]
    public Task<IResult> Suggest(string? q)
        => Send(new SuggestContents(RequestContext.Of(HttpContext), q), ReaderResponses.Ok);
}
