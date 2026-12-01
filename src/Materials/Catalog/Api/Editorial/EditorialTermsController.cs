using System.Net.Mime;
using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using Materials.Shared.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Redakcja: słownik pojęć (kod + język). Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/terms")]
[Authorize(Policy = Scopes.ContentRead)]
public sealed class EditorialTermsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista wpisów słownika (stronicowanie kursorem).</summary>
    /// <param name="language">Kod języka wpisów.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<TermDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List(string? language, string? cursor, int? limit)
        => Send(new ListTerms(language, cursor, limit), TypedResults.Ok);

    /// <summary>Wpis słownika w języku.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<TermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Get(string code, string language)
        => Send(new GetTerm(code, language), TypedResults.Ok);

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}/{language}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    [ProducesResponseType<TermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<TermDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Upsert(string code, string language, TermInput input)
        => Send(new UpsertTerm(code, language, input), result => EditorialResults.Upserted(Request, result));

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code, string language)
        => Send(new DeleteTerm(code, language), EditorialResults.NoContent);
}
