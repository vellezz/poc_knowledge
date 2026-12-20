using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using Microsoft.Extensions.Logging;

namespace Media.Application.Features;

/// <summary>Deletes a file with everything it has in the storage and in Vimeo.</summary>
internal sealed partial class MediaFileRemover(
    IMediaFileRepository files, IMediaStorage storage, IVideoPlatform videos, TimeProvider clock, ILogger<MediaFileRemover> logger)
{
    public async Task<Result> RemoveAsync(MediaFile file, CancellationToken ct)
    {
        file.Delete(clock.GetUtcNow());
        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out var conflict)) return conflict;

        // The row is gone first, so no address is given for an object being removed.
        await RemoveObjectsAsync(file.Code, file.StorageKeys(), file.Vimeo?.VideoId, ct);
        return Result.Success();
    }

    /// <summary>Deletes what no row points at any more.</summary>
    public async Task RemoveObjectsAsync(MediaCode code, IEnumerable<string> keys, string? videoId, CancellationToken ct)
    {
        foreach (var key in keys)
        {
            await storage.DeleteAsync(key, ct);
        }

        if (videoId is null) return;
        try
        {
            await videos.DeleteAsync(videoId, ct);
        }
        catch (Exception e) when (e is VideoPlatformBusyException or HttpRequestException)
        {
            LogVideoLeft(logger, videoId, code.Value, e); // the file is gone for everyone; only its private video stays in the account
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Film {VideoId} usuniętego pliku {Code} został w Vimeo; trzeba go usunąć ręcznie.")]
    private static partial void LogVideoLeft(ILogger logger, string videoId, string code, Exception exception);
}
