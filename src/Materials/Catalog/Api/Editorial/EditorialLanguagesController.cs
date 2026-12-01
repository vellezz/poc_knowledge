using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Redakcja: słownik języków. Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/languages")]
[Authorize(Policy = Scopes.ContentRead)]
public sealed class EditorialLanguagesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Wszystkie wpisy słownika w kopercie <c>{ items }</c>.</summary>
    [HttpGet]
    public Task<IResult> List()
        => Send(new ListLanguages(), TypedResults.Ok);

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    public Task<IResult> Upsert(string code, LanguageInput input)
        => Send(new UpsertLanguage(code, input), result => EditorialResults.Upserted(Request, result));

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    [HttpDelete("{code}")]
    [Authorize(Policy = Scopes.DictionariesWrite)]
    public Task<IResult> Delete(string code)
        => Send(new DeleteLanguage(code), EditorialResults.NoContent);
}
