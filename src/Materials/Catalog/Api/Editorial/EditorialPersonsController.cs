using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Redakcja: słownik osób (kod + język). Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/persons")]
[Authorize(Policy = Scopes.ContentRead)]
public sealed class EditorialPersonsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista wpisów słownika (stronicowanie kursorem).</summary>
    /// <param name="language">Kod języka wpisów.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    public Task<IResult> List(string? language, string? cursor, int? limit)
        => Send(new ListPersons(language, cursor, limit), TypedResults.Ok);

    /// <summary>Wpis słownika w języku.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpGet("{code}/{language}")]
    public Task<IResult> Get(string code, string language)
        => Send(new GetPerson(code, language), TypedResults.Ok);

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}/{language}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    public Task<IResult> Upsert(string code, string language, PersonInput input)
        => Send(new UpsertPerson(code, language, input), result => EditorialResults.Upserted(Request, result));

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    public Task<IResult> Delete(string code, string language)
        => Send(new DeletePerson(code, language), EditorialResults.NoContent);
}
