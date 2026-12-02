using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.DeleteTerm;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Application.Features.Terms.ListTerms;
using Materials.Application.Features.Terms.UpsertTerm;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: słownik pojęć (kod + język). Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/terms")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialTermsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista wpisów słownika (stronicowanie kursorem).</summary>
    /// <param name="language">Kod języka wpisów.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<DictionariesTermDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List(string? language, string? cursor, int? limit)
    {
        return Send(new ListTerms(language, cursor, limit), TypedResults.Ok);
    }

    /// <summary>Wpis słownika w języku.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get(string code, string language)
    {
        return Send(new GetTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language)), TypedResults.Ok);
    }

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Upsert(string code, string language, TermInput input)
    {
        return Send(new UpsertTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), result => EditorialResults.Upserted(Request, result));
    }

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code, string language)
    {
        return Send(new DeleteTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language)), EditorialResults.NoContent);
    }
}
