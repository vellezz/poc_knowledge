using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.DeleteLanguage;
using Materials.Application.Features.Languages.ListLanguages;
using Materials.Application.Features.Languages.UpsertLanguage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: słownik języków. Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/languages")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialLanguagesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Wszystkie wpisy słownika w kopercie <c>{ items }</c>.</summary>
    [HttpGet]
    [ProducesResponseType<ItemList<LanguageDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List()
        => Send(new ListLanguages(), TypedResults.Ok);

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Upsert(string code, LanguageInput input)
        => Send(new UpsertLanguage(RequestCodes.Language(code), input), result => EditorialResults.Upserted(Request, result));

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    [HttpDelete("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code)
        => Send(new DeleteLanguage(RequestCodes.Language(code)), EditorialResults.NoContent);
}
