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
    private const string WebVtt = "text/vtt";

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

    /// <summary>Zapisuje napisy WebVTT pliku audio w języku (ciało <c>text/vtt</c>, do 2 MB).</summary>
    [HttpPut("subtitles")]
    [Consumes(WebVtt)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> PutSubtitles(string code, string language, CancellationToken cancellationToken)
    {
        // Read up to one byte over the limit: enough to know the size without holding an unlimited body.
        using var content = new MemoryStream();
        await CopyAtMostAsync(Request.Body, content, MediaLimits.SubtitlesMaxBytes + 1, cancellationToken);
        content.Position = 0;
        var result = await sender.Send(new PutSubtitlesCommand(code, language, content, content.Length), cancellationToken);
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

    private static async Task CopyAtMostAsync(Stream source, Stream target, long limit, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        int read;
        while (target.Length < limit
               && (read = await source.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, limit - target.Length)), cancellationToken)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }
}
