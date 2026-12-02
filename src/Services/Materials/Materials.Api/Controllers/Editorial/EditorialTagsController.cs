using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.DeleteTag;
using Materials.Application.Features.Tags.GetTag;
using Materials.Application.Features.Tags.ListTags;
using Materials.Application.Features.Tags.UpsertTag;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: słownik tagów (kod + język). Zmienia redaktor i operator (D5), czyta każda rola panelu.</summary>
[ApiController]
[Route("v1/editorial/tags")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialTagsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista wpisów słownika (stronicowanie kursorem).</summary>
    /// <param name="language">Kod języka wpisów.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<TagDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List(string? language, string? cursor, int? limit)
        => Send(new ListTags(language, cursor, limit), TypedResults.Ok);

    /// <summary>Wpis słownika w języku.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpGet("{code}/{language}")]
    [ProducesResponseType<TagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Get(string code, string language)
        => Send(new GetTag(RequestCodes.Dictionary(code), RequestCodes.Language(language)), TypedResults.Ok);

    /// <summary>Tworzy albo nadpisuje wpis: 201 z adresem, gdy powstał, 200, gdy nadpisano istniejący.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    /// <param name="input">Treść wpisu.</param>
    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<TagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<TagDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Upsert(string code, string language, TagInput input)
        => Send(new UpsertTag(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), result => EditorialResults.Upserted(Request, result));

    /// <summary>Usuwa wpis; 204.</summary>
    /// <param name="code">Kod wpisu.</param>
    /// <param name="language">Kod języka.</param>
    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code, string language)
        => Send(new DeleteTag(RequestCodes.Dictionary(code), RequestCodes.Language(language)), EditorialResults.NoContent);
}
