using System.Net.Mime;
using Materials.Catalog.Application.Features.Search;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Redakcja: przebudowa indeksu wyszukiwania języka (operator).</summary>
[ApiController]
[Route("v1/editorial/search")]
[Authorize(Policy = Scopes.ContentRead)]
public sealed class EditorialSearchIndexController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Przebudowuje indeks języka z opublikowanych wersji; zwraca liczbę zaindeksowanych dokumentów.</summary>
    /// <param name="language">Kod języka indeksu.</param>
    [HttpPost("reindex")]
    [Authorize(Policy = Scopes.ContentDelete)]
    [ProducesResponseType<ReindexResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Reindex(string? language)
        => Send(new ReindexSearch(language), TypedResults.Ok);
}
