using Media.Api.Http;
using Media.Application.Ports;
using Media.Domain;
using Media.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace Media.Api.Controllers;

/// <summary>The files of a DFS share. The signature of the address is the permission, as with the addresses of S3 and Azure, so no token is needed.</summary>
[Route("v1/media/content")]
[AllowAnonymous]
public sealed class MediaContentController(IMediaStorage storage, TimeProvider clock) : ApiControllerBase
{
    // The file is served from the domain of an application, so a script in an uploaded SVG must not run there.
    private const string ContentSecurityPolicy = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new() { Mappings = { [".ogg"] = "audio/ogg", [".vtt"] = "text/vtt" } };

    /// <summary>Plik z udziału DFS pod podpisanym adresem (tylko gdy magazynem jest DFS); obsługuje <c>Range</c>.</summary>
    [HttpGet("{**key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    public IResult Get(string key, [FromQuery] string? purpose, [FromQuery] long expires, [FromQuery] string? signature, [FromServices] DfsUrlSigner? signer)
    {
        if (storage is not DfsMediaStorage share || signer is null) return Problem(MediaErrors.ContentNotFound());
        if (!signer.IsValid(key, purpose, expires, signature)) return Problem(MediaErrors.AddressRefused());
        if (share.FindPath(key) is not { } path) return Problem(MediaErrors.ContentNotFound());

        var left = DateTimeOffset.FromUnixTimeSeconds(expires) - clock.GetUtcNow();
        Response.Headers.CacheControl = $"private, max-age={(long)left.TotalSeconds}";
        Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
        Response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.PhysicalFile(
            path,
            ContentTypes.TryGetContentType(path, out var type) ? type : "application/octet-stream",
            purpose == DfsUrlSigner.NameOf(UrlPurpose.Download) ? Path.GetFileName(path) : null,
            enableRangeProcessing: true);
    }

    /// <summary>Nagłówki pliku bez treści.</summary>
    [HttpHead("{**key}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IResult Head(string key, [FromQuery] string? purpose, [FromQuery] long expires, [FromQuery] string? signature, [FromServices] DfsUrlSigner? signer)
    {
        return Get(key, purpose, expires, signature, signer);
    }
}
