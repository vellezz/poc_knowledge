using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>Zapytanie w drugą stronę dla czytelnika (sekcja „Tu zdobędziesz tę wiedzę”): opublikowane materiały wskazujące kod.</summary>
[ApiController]
[Route("v1/catalog/references")]
[Authorize(Policy = Policies.Reader)]
[ReaderRequest]
public sealed class CatalogReferencesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Opublikowane, widoczne materiały, które odwołują się do kodu.</summary>
    /// <param name="kind">Rodzaj odwołania (np. <c>quiz</c>, <c>exercise</c>, <c>term</c>, <c>content</c>).</param>
    /// <param name="code">Kod, na który wskazują materiały.</param>
    /// <param name="role">Rola odwołania (np. <c>checks</c>, <c>suggests</c>).</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    public Task<IResult> Find(string? kind, string? code, string? role, string? cursor, int? limit)
        => Send(new FindReferencingContents(RequestContext.Of(HttpContext), kind, code, role, cursor, limit), ReaderResponses.Ok);
}
