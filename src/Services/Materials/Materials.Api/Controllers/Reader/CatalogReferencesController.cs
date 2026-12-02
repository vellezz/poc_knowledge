using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindReferencingContents;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

/// <summary>Zapytanie w drugą stronę dla czytelnika (sekcja „Tu zdobędziesz tę wiedzę”): opublikowane materiały wskazujące kod.</summary>
[ApiController]
[Route("v1/catalog/references")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogReferencesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Opublikowane, widoczne materiały, które odwołują się do kodu.</summary>
    /// <param name="kind">Rodzaj odwołania (np. <c>quiz</c>, <c>exercise</c>, <c>term</c>, <c>content</c>).</param>
    /// <param name="code">Kod, na który wskazują materiały.</param>
    /// <param name="role">Rola odwołania (np. <c>checks</c>, <c>suggests</c>).</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet]
    [ProducesResponseType<Page<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Find([FromQuery] ReaderParameters reader, string? kind, string? code, string? role, string? cursor, int? limit)
        => Send(new FindReferencingContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), kind, code, role, cursor, limit), ReaderResponses.Ok);
}
