using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

/// <summary>Synchronizacja różnicowa materiałów czytelnika (przez BFF).</summary>
[ApiController]
[Route("v1/catalog/sync")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogSyncController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Materiały zmienione od tokenu, identyfikatory tych, które przestały być widoczne, i token następnego wywołania.</summary>
    /// <param name="since">Token z poprzedniej synchronizacji; brak to pełna synchronizacja.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet]
    [ProducesResponseType<SyncResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> Sync([FromQuery] ReaderParameters reader, string? since)
        => Send(new SyncContents(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), since), ReaderResponses.Ok);
}
