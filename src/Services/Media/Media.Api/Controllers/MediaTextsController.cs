using Media.Api.Http;
using Media.Api.Requests;
using Media.Application;
using Media.Application.Features;
using Media.Domain;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Media.Api.Controllers;

[Route("v1/media/{code}/texts/{language}")]
[Authorize(Policy = MediaScopes.Write)]
public sealed class MediaTextsController(ISender sender) : ApiControllerBase
{
    /// <summary>Zapisuje teksty pliku w języku (zastępuje poprzednie).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Put(string code, string language, MediaTextsRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PutMediaTextsCommand(code, language, request.Alt, request.Caption, request.Transcript), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    /// <summary>Usuwa teksty pliku w języku razem z napisami.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteMediaTextsCommand(code, language), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    /// <summary>Zapisuje napisy WebVTT pliku audio w języku (część <c>file</c> formularza multipart, typ <c>text/vtt</c>, do 2 MB).</summary>
    [HttpPut("subtitles")]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> PutSubtitles(string code, string language, CancellationToken cancellationToken)
    {
        // The reader stops a part a byte past the limit; the use case tells that apart as too large.
        if (await MultipartFile.OpenAsync(Request, MediaLimits.SubtitlesMaxBytes + 1, cancellationToken) is not { } file)
            return Problem(MediaErrors.FilePartMissing());
        var result = await sender.Send(new PutSubtitlesCommand(code, language, file.Content, file.ContentType), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }

    /// <summary>Usuwa napisy pliku w języku.</summary>
    [HttpDelete("subtitles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> DeleteSubtitles(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteSubtitlesCommand(code, language), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
