using System.Net.Mime;
using Media.Api.Http;
using Media.Api.Requests;
using Media.Application;
using Media.Application.Features;
using Media.Application.Paging;
using Media.Application.Ports;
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

    /// <summary>Lista plików. To POST, bo listy kodów nie zmieściłyby się w adresie.</summary>
    [HttpPost("search")]
    [ProducesResponseType<Page<MediaListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Search(SearchMediaRequest request, CancellationToken cancellationToken)
    {
        var search = new MediaSearch(request.Kind, request.Q, request.SizeBytes, request.Language, request.Codes, request.UsedCodes);
        var result = await sender.Send(new ListMediaQuery(search, request.View, request.Sort, request.Cursor, request.Limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    /// <summary>Liczba plików w każdym widoku listy.</summary>
    [HttpPost("counts")]
    [ProducesResponseType<MediaCounts>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Count(CountMediaRequest request, CancellationToken cancellationToken)
    {
        var search = new MediaSearch(request.Kind, request.Q, null, request.Language, request.Codes, request.UsedCodes);
        var result = await sender.Send(new CountMediaQuery(search), cancellationToken);
        if (!result.TryGetValue(out var counts, out var failure)) return Problem(failure);
        return TypedResults.Ok(counts);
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

    /// <summary>Zmienia nazwę pliku; rozszerzenie zostaje.</summary>
    [HttpPut("{code}/name")]
    [Authorize(Policy = MediaScopes.Write)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Rename(string code, RenameMediaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RenameMediaCommand(code, request.FileName), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    /// <summary>Zastępuje plik innym tego samego rodzaju (część <c>file</c> formularza multipart); kod i teksty zostają, więc zmienia się wszędzie, gdzie go użyto. Filmu nie można zastąpić.</summary>
    [HttpPut("{code}/file")]
    [Authorize(Policy = MediaScopes.Write)]
    [RequestSizeLimit(UploadBodyLimit)]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType<MediaSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Replace(string code, CancellationToken cancellationToken)
    {
        if (await MultipartFile.OpenAsync(Request, UploadBodyLimit, cancellationToken) is not { } file) return Problem(MediaErrors.FilePartMissing());
        var result = await sender.Send(new ReplaceMediaFileCommand(code, file.Content, file.ContentType, file.FileName), cancellationToken);
        if (!result.TryGetValue(out var summary, out var failure)) return Problem(failure);
        return TypedResults.Ok(summary);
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
