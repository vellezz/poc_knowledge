using System.Net.Mime;
using Media.Api.Http;
using Media.Api.Requests;
using Media.Application;
using Media.Application.Features;
using Media.Application.Paging;
using Media.Domain;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Media.Api.Controllers;

[Route("v1/media")]
[Authorize(Policy = MediaScopes.Read)]
public sealed class MediaController(ISender sender) : ApiControllerBase
{
    // The largest file and the room of the multipart envelope around it; a larger body is refused before it is read.
    private const long UploadBodyLimit = MediaLimits.LargestFileBytes + 1024 * 1024;

    /// <summary>Wgrywa plik (jedna część <c>file</c> formularza multipart); typ pliku bierze z nagłówka tej części. <c>contentId</c> albo <c>courseId</c> wyznacza katalog w magazynie.</summary>
    [HttpPost]
    [Authorize(Policy = MediaScopes.Write)]
    [RequestSizeLimit(UploadBodyLimit)]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upload([FromQuery] Guid? contentId, [FromQuery] Guid? courseId, CancellationToken cancellationToken)
    {
        if (await MultipartFile.OpenAsync(Request, UploadBodyLimit, cancellationToken) is not { } file) return Problem(MediaErrors.FilePartMissing());
        var result = await sender.Send(new UploadMediaCommand(file.Content, file.ContentType, file.FileName, contentId, courseId), cancellationToken);
        if (!result.TryGetValue(out var summary, out var failure)) return Problem(failure);
        return TypedResults.Created($"/v1/media/{summary.Code}", summary);
    }

    /// <summary>Rejestruje wideo i zwraca adres, na który panel wysyła plik protokołem tus prosto do Vimeo. <c>contentId</c> albo <c>courseId</c> jak przy wgraniu pliku.</summary>
    [HttpPost("videos")]
    [Authorize(Policy = MediaScopes.Write)]
    [ProducesResponseType<RegisteredVideo>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> RegisterVideo(
        [FromQuery] Guid? contentId, [FromQuery] Guid? courseId, RegisterVideoRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RegisterVideoCommand(request.FileName, request.ContentType, request.SizeBytes, contentId, courseId), cancellationToken);
        if (!result.TryGetValue(out var video, out var failure)) return Problem(failure);
        return TypedResults.Created($"/v1/media/{video.Code}", video);
    }

    /// <summary>Lista plików od najnowszych, do wyboru w panelu; <c>q</c> szuka w oryginalnej nazwie pliku.</summary>
    [HttpGet]
    [ProducesResponseType<Page<MediaListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? kind, string? q, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMediaQuery(kind, q, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    /// <summary>Plik z tekstami we wszystkich językach.</summary>
    [HttpGet("{code}")]
    [ProducesResponseType<MediaDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMediaQuery(code), cancellationToken);
        if (!result.TryGetValue(out var detail, out var failure)) return Problem(failure);
        return TypedResults.Ok(detail);
    }

    /// <summary>Usuwa plik i jego obiekty w magazynie; wydane adresy przestają działać.</summary>
    [HttpDelete("{code}")]
    [Authorize(Policy = MediaScopes.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteMediaCommand(code), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    /// <summary>Sprawdza, które pliki istnieją (bez adresów), np. przed publikacją.</summary>
    [HttpPost("lookup")]
    [ProducesResponseType<LookupResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Lookup(LookupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LookupMediaQuery(request.Codes), cancellationToken);
        if (!result.TryGetValue(out var lookup, out var failure)) return Problem(failure);
        return TypedResults.Ok(lookup);
    }
}
