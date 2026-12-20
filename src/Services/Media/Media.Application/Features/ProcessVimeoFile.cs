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
                // The recording stays in the storage too: an earlier version is sent to Vimeo again from there when it is restored.
                file.VimeoReady();
                break;
            default:
                LogRefused(logger, file.Code.Value, status);
                file.VimeoFailed();
                break;
        }

        await files.SaveChangesAsync(ct); // after a conflict the same check comes again when the lease ends
    }

    private async Task SendAsync(MediaFile file, CancellationToken ct)
    {
        var attempt = new Attempt(file.StorageKey);
        Action change;
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(settings.ConversionTimeout);
        try
        {
            await ConvertAndUploadAsync(file, attempt, limited.Token);
            return;
        }
        catch (VideoPlatformBusyException e)
        {
            LogPostponed(logger, file.Code.Value, e);
            change = () => file.RetryVimeoAt(e.RetryAt, countsAsAttempt: false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            file.RetryVimeoAt(clock.GetUtcNow(), countsAsAttempt: false); // the worker is stopping; another one starts over at once
            await files.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception e)
        {
            var number = file.Vimeo!.Attempts + 1;
            var last = number >= settings.MaxAttempts;
            LogFailedAttempt(logger, file.Code.Value, number, settings.MaxAttempts, e);
            var retryAt = clock.GetUtcNow() + settings.RetryDelay * Math.Pow(2, number - 1);
            change = () =>
            {
                file.RetryVimeoAt(retryAt, countsAsAttempt: true);
                if (last) file.VimeoFailed();
            };
            if (last) await CleanUpAsync(file, attempt);
        }

        if (!await SaveAsync(file, change, ct)) await CleanUpAsync(file, attempt);
    }

    private async Task ConvertAndUploadAsync(MediaFile file, Attempt attempt, CancellationToken ct)
    {
        if (file.Vimeo!.VideoId is { } previous) await videos.DeleteAsync(previous, ct);

        // The container has no room for files and Vimeo wants the size up front, so the MP4 waits in the storage.
        var converted = MediaKey.Converted(file.StorageKey);
        var input = await storage.GetConverterInputAsync(file.StorageKey, settings.ConversionTimeout + LeaseMargin, ct);
        await converter.ConvertToMp4Async(input, (mp4, token) => storage.UploadAsync(converted, mp4, Mp4, token), ct);

        if (!await UploadAsync(file, attempt, converted, ct))
        {
            await CleanUpAsync(file, attempt);
            return;
        }

        // Before the state changes: a removal that fails repeats the attempt instead of spoiling a video that is already there.
        await storage.DeleteAsync(converted, ct);
        var checkAt = clock.GetUtcNow() + settings.StatusCheckInterval;
        if (!await SaveAsync(file, () => file.VimeoProcessing(checkAt), ct)) await CleanUpAsync(file, attempt);
    }

    // False when the file has been deleted in the meantime. The object is closed on return; an open file on a share cannot be removed.
    private async Task<bool> UploadAsync(MediaFile file, Attempt attempt, string converted, CancellationToken ct)
    {
        await using var stored = await storage.OpenReadAsync(converted, ct);
        var video = await videos.CreateAsync(file.Code, file.OriginalFileName, stored.SizeBytes, ct);
        attempt.VideoId = video.VideoId;
        if (!await SaveAsync(file, () => file.VimeoUploadStarted(video.VideoId), ct)) return false;

        await videos.UploadAsync(video.UploadUrl, stored.Content, stored.SizeBytes, ct);
        return true;
    }

    /// <summary>Saves a step of the worker. An editor who changed the file in the meantime (its name, its rights, the bin) is no reason
    /// to throw the conversion away: the row is read again and the step is taken once more. False when the file is gone for good
    /// or holds another recording by now.</summary>
    private async Task<bool> SaveAsync(MediaFile file, Action change, CancellationToken ct)
    {
        var key = file.StorageKey;
        change();
        while ((await files.SaveChangesAsync(ct)).TryGetFailure(out _))
        {
            if (!await files.ReloadAsync(file, ct) || file.StorageKey != key || file.Vimeo is null) return false;
            change();
        }

        return true;
    }

    // After the file has been deleted or replaced in the meantime, before its video and its MP4 were there to delete.
    private async Task CleanUpAsync(MediaFile file, Attempt attempt)
    {
        await storage.DeleteAsync(MediaKey.Converted(attempt.StorageKey), CancellationToken.None);
        if (attempt.VideoId is not { } videoId) return;
        try
        {
            await videos.DeleteAsync(videoId, CancellationToken.None);
        }
        catch (Exception e) when (e is VideoPlatformBusyException or HttpRequestException)
        {
            LogVideoLeft(logger, videoId, file.Code.Value, e);
        }
    }

    /// <summary>What one sending made, kept apart from the file, which may be read again in the meantime.</summary>
    private sealed class Attempt(string storageKey)
    {
        public string StorageKey { get; } = storageKey;

        public string? VideoId { get; set; }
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
