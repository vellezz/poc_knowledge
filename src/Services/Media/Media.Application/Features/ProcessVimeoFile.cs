using Media.Application.Ports;
using Media.Domain;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Media.Application.Features;

/// <summary>One step of one file on its way to Vimeo; false when no file was due.</summary>
public sealed record ProcessVimeoFileCommand : IRequest<bool>;

internal sealed partial class ProcessVimeoFileHandler(
    IMediaFileRepository files, IMediaStorage storage, IVideoPlatform videos, IAudioConverter converter, MediaFileRemover remover, WorkerSettings settings,
    TimeProvider clock, ILogger<ProcessVimeoFileHandler> logger) : IRequestHandler<ProcessVimeoFileCommand, bool>
{
    private const string Mp4 = "video/mp4";

    // A worker that dies leaves its file to others after the lease; a living one is stopped before it ends.
    private static readonly TimeSpan LeaseMargin = TimeSpan.FromMinutes(1);

    public async Task<bool> Handle(ProcessVimeoFileCommand command, CancellationToken cancellationToken)
    {
        if (await files.ClaimForVimeoAsync(clock.GetUtcNow(), settings.ConversionTimeout + LeaseMargin, cancellationToken) is not { } file) return false;

        if (file.Vimeo!.State == VimeoState.Pending) await SendAsync(file, cancellationToken);
        else await CheckAsync(file, cancellationToken);
        return true;
    }

    private async Task CheckAsync(MediaFile file, CancellationToken ct)
    {
        var next = clock.GetUtcNow() + settings.StatusCheckInterval;
        VideoStatus status;
        try
        {
            status = await videos.GetStatusAsync(file.Vimeo!.VideoId!, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            LogNoStatus(logger, file.Code.Value, e);
            file.RetryVimeoAt(e is VideoPlatformBusyException busy ? busy.RetryAt : next, countsAsAttempt: false);
            await files.SaveChangesAsync(ct);
            return;
        }

        switch (status)
        {
            case VideoStatus.Uploading when IsAbandoned(file):
                LogAbandoned(logger, file.Code.Value);
                await remover.RemoveAsync(file, ct);
                return;
            case VideoStatus.Uploading:
                file.RetryVimeoAt(next, countsAsAttempt: false);
                break;
            case VideoStatus.Processing:
                file.VimeoProcessing(next);
                break;
            case VideoStatus.Ready:
                // From now on the audio lives in Vimeo only; a failed save repeats the removal, which is harmless.
                if (file.Kind == MediaKind.Audio) await storage.DeleteAsync(file.StorageKey, ct);
                file.VimeoReady();
                break;
            default:
                LogRefused(logger, file.Code.Value, status);
                file.VimeoFailed();
                break;
        }

        await files.SaveChangesAsync(ct); // a conflict means the file has been deleted, with its video
    }

    private async Task SendAsync(MediaFile file, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(settings.ConversionTimeout);
        try
        {
            await ConvertAndUploadAsync(file, limited.Token);
            return;
        }
        catch (VideoPlatformBusyException e)
        {
            LogPostponed(logger, file.Code.Value, e);
            file.RetryVimeoAt(e.RetryAt, countsAsAttempt: false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            file.RetryVimeoAt(clock.GetUtcNow(), countsAsAttempt: false); // the worker is stopping; another one starts over at once
            await files.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception e)
        {
            var attempt = file.Vimeo!.Attempts + 1;
            LogFailedAttempt(logger, file.Code.Value, attempt, settings.MaxAttempts, e);
            file.RetryVimeoAt(clock.GetUtcNow() + settings.RetryDelay * Math.Pow(2, attempt - 1), countsAsAttempt: true);
            if (attempt >= settings.MaxAttempts)
            {
                file.VimeoFailed();
                await CleanUpAsync(file);
            }
        }

        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out _)) await CleanUpAsync(file);
    }

    private async Task ConvertAndUploadAsync(MediaFile file, CancellationToken ct)
    {
        if (file.Vimeo!.VideoId is { } previous) await videos.DeleteAsync(previous, ct);

        // The container has no room for files and Vimeo wants the size up front, so the MP4 waits in the storage.
        var converted = MediaKey.Converted(file.StorageKey);
        var input = await storage.GetConverterInputAsync(file.StorageKey, settings.ConversionTimeout + LeaseMargin, ct);
        await converter.ConvertToMp4Async(input, (mp4, token) => storage.UploadAsync(converted, mp4, Mp4, token), ct);

        if (!await UploadAsync(file, converted, ct))
        {
            await CleanUpAsync(file);
            return;
        }

        // Before the state changes: a removal that fails repeats the attempt instead of spoiling a video that is already there.
        await storage.DeleteAsync(converted, ct);
        file.VimeoProcessing(clock.GetUtcNow() + settings.StatusCheckInterval);
        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out _)) await CleanUpAsync(file);
    }

    // False when the file has been deleted in the meantime. The object is closed on return; an open file on a share cannot be removed.
    private async Task<bool> UploadAsync(MediaFile file, string converted, CancellationToken ct)
    {
        await using var stored = await storage.OpenReadAsync(converted, ct);
        var video = await videos.CreateAsync(file.Code, file.OriginalFileName, stored.SizeBytes, ct);
        file.VimeoUploadStarted(video.VideoId);
        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out _)) return false;

        await videos.UploadAsync(video.UploadUrl, stored.Content, stored.SizeBytes, ct);
        return true;
    }

    // Also after a conflict: the file has been deleted in the meantime, before its video and its MP4 were there to delete.
    private async Task CleanUpAsync(MediaFile file)
    {
        await storage.DeleteAsync(MediaKey.Converted(file.StorageKey), CancellationToken.None);
        if (file.Vimeo?.VideoId is not { } videoId) return;
        try
        {
            await videos.DeleteAsync(videoId, CancellationToken.None);
        }
        catch (Exception e) when (e is VideoPlatformBusyException or HttpRequestException)
        {
            LogVideoLeft(logger, videoId, file.Code.Value, e);
        }
    }

    private bool IsAbandoned(MediaFile file)
        => file.Vimeo!.State == VimeoState.Uploading && clock.GetUtcNow() - file.CreatedAt >= settings.AbandonedUploadAfter;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Nie udało się sprawdzić stanu pliku {Code} w Vimeo.")]
    private static partial void LogNoStatus(ILogger logger, string code, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Plik wideo {Code} nigdy nie został wysłany; usuwam go.")]
    private static partial void LogAbandoned(ILogger logger, string code);

    [LoggerMessage(Level = LogLevel.Error, Message = "Vimeo nie przetworzyło pliku {Code}: {Status}.")]
    private static partial void LogRefused(ILogger logger, string code, VideoStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Vimeo jest niedostępne; plik {Code} czeka.")]
    private static partial void LogPostponed(ILogger logger, string code, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Plik {Code} nie trafił do Vimeo (próba {Attempt} z {MaxAttempts}).")]
    private static partial void LogFailedAttempt(ILogger logger, string code, int attempt, int maxAttempts, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Film {VideoId} pliku {Code} został w Vimeo; trzeba go usunąć ręcznie.")]
    private static partial void LogVideoLeft(ILogger logger, string videoId, string code, Exception exception);
}
