using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Search.ReindexSearch;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: przebudowa indeksu wyszukiwania języka (operator).</summary>
[ApiController]
[Route("v1/editorial/search")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialSearchIndexController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Przebudowuje indeks języka z opublikowanych wersji; zwraca liczbę zaindeksowanych dokumentów.</summary>
    /// <param name="language">Kod języka indeksu.</param>
    [HttpPost("reindex")]
    [Authorize(Policy = MaterialsScopes.SearchReindex)]
    [ProducesResponseType<ReindexResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Reindex(string? language)
        => Send(new ReindexSearch(RequestCodes.Language(language)), TypedResults.Ok);
}
