using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using Microsoft.Extensions.Logging;

namespace Media.Application.Features;

/// <summary>Deletes a file for good, with everything it has in the storage and in Vimeo.</summary>
internal sealed partial class MediaFileRemover(
    IMediaFileRepository files, IMediaStorage storage, IVideoPlatform videos, ILogger<MediaFileRemover> logger)
{
    public async Task<Result> RemoveAsync(MediaFile file, CancellationToken ct)
    {
        files.Remove(file);
        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out var conflict)) return conflict;

        // The row is gone first, so no address is given for an object being removed.
        await RemoveObjectsAsync(file.Code, file.StorageKeys(), file.Vimeo?.VideoId);
        return Result.Success();
    }

    /// <summary>Deletes what no row points at any more. The rows are saved by now, so a request that is given up does not stop it,
    /// and what could not be deleted is logged instead of failing a change that has already been made.</summary>
    public async Task RemoveObjectsAsync(MediaCode code, IEnumerable<string> keys, string? videoId)
    {
        foreach (var key in keys)
        {
            try
            {
                await storage.DeleteAsync(key, CancellationToken.None);
            }
            catch (Exception e)
            {
                LogObjectLeft(logger, key, code.Value, e);
            }
        }

        if (videoId is null) return;
        try
        {
            await videos.DeleteAsync(videoId, CancellationToken.None);
        }
        catch (Exception e) when (e is VideoPlatformBusyException or HttpRequestException)
        {
            LogVideoLeft(logger, videoId, code.Value, e); // the file is gone for everyone; only its private video stays in the account
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Obiekt {Key} pliku {Code} został w magazynie; trzeba go usunąć ręcznie.")]
    private static partial void LogObjectLeft(ILogger logger, string key, string code, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Film {VideoId} usuniętego pliku {Code} został w Vimeo; trzeba go usunąć ręcznie.")]
    private static partial void LogVideoLeft(ILogger logger, string videoId, string code, Exception exception);
}
