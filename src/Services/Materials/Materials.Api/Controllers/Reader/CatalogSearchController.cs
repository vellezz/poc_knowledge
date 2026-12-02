using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Search.SearchContents;
using Materials.Application.Features.Search.SuggestContents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

/// <summary>Wyszukiwanie materiałów dla czytelnika (przez BFF): experience i język z wymaganych parametrów żądania.</summary>
[ApiController]
[Route("v1/catalog/search")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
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
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet]
    [ProducesResponseType<SearchPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Search([FromQuery] ReaderParameters reader, string? q, string? type, string? tag, string? level, string? ageBand, string? cursor, int? limit)
        => Send(new SearchContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), q, type, tag, level, ageBand, cursor, limit), ReaderResponses.Ok);

    /// <summary>Podpowiedzi tytułów dla wpisywanego tekstu.</summary>
    /// <param name="q">Wpisywany tekst.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("suggest")]
    [ProducesResponseType<IReadOnlyList<Suggestion>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Suggest([FromQuery] ReaderParameters reader, string? q)
        => Send(new SuggestContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), q), ReaderResponses.Ok);
}
