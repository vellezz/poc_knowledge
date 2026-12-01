using System.Net.Mime;
using Materials.Catalog.Application.Features.Contents;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using Materials.Shared.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>
/// Redakcja: materiały (D5 — tworzy i dodaje wersje autor, usuwa operator, czyta każda rola panelu).
/// </summary>
[ApiController]
[Route("v1/editorial/contents")]
[Authorize(Policy = Scopes.ContentRead)]
public sealed class EditorialContentsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Tworzy materiał; 201 z adresem i identyfikatorem.</summary>
    /// <param name="body">Slug i typ materiału.</param>
    [HttpPost]
    [Authorize(Policy = Scopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Create(CreateContentRequest body)
        => Send(new CreateContent(body.Slug, body.Type), EditorialResults.CreatedContent);

    /// <summary>Lista materiałów panelu z filtrami (stronicowanie kursorem).</summary>
    /// <param name="state">Stan wersji.</param>
    /// <param name="language">Kod języka wersji.</param>
    /// <param name="q">Fragment sluga albo tytułu.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<ContentListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List(string? state, string? language, string? q, string? cursor, int? limit)
        => Send(new ListContents(state, language, q, cursor, limit), TypedResults.Ok);

    /// <summary>Materiał z wersjami we wszystkich językach.</summary>
    /// <param name="id">Identyfikator materiału.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Get(Guid id)
        => Send(new GetContent(id), TypedResults.Ok);

    /// <summary>Miękkie usunięcie materiału (operator); 204.</summary>
    /// <param name="id">Identyfikator materiału.</param>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Scopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(Guid id)
        => Send(new DeleteContent(id, User.UserId(), User.EditorialGrants()), EditorialResults.NoContent);

    /// <summary>Nowa wersja materiału w języku (pusta albo kopia wskazanej wersji); 201 z <c>ETag</c> = <c>rowVersion</c>.</summary>
    /// <param name="id">Identyfikator materiału.</param>
    /// <param name="body">Język i opcjonalna wersja źródłowa.</param>
    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = Scopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    [RowVersionETag]
    public Task<IResult> AddVersion(Guid id, CreateVersionRequest body)
        => Send(new CreateVersion(id, body.Language, body.FromVersionId, User.UserId()), created => EditorialResults.CreatedVersion(Response, created));
}
