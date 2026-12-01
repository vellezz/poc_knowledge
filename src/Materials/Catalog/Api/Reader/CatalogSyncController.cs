using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>Synchronizacja różnicowa materiałów czytelnika (przez BFF).</summary>
[ApiController]
[Route("v1/catalog/sync")]
[Authorize(Policy = Policies.Reader)]
[ReaderRequest]
public sealed class CatalogSyncController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Materiały zmienione od tokenu, identyfikatory tych, które przestały być widoczne, i token następnego wywołania.</summary>
    /// <param name="since">Token z poprzedniej synchronizacji; brak to pełna synchronizacja.</param>
    [HttpGet]
    public Task<IResult> Sync(string? since)
        => Send(new SyncContents(RequestContext.Of(HttpContext), since), ReaderResponses.Ok);
}
