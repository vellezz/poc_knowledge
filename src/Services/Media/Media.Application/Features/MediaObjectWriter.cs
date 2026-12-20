using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Features;

internal static class MediaObjectWriter
{
    /// <summary>Stores a file read forward once and gives its size, known only afterwards; a file over the limit of its kind leaves nothing.</summary>
    public static async Task<Result<long>> WriteAsync(this IMediaStorage storage, string key, Stream content, MediaContentType type, CancellationToken ct)
    {
        var maxBytes = MediaLimits.MaxBytes(type.Kind);
        var limited = new SizeLimitedStream(content, maxBytes);
        try
        {
            await storage.UploadAsync(key, limited, type.Value, ct);
        }
        catch when (limited.Exceeded)
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            return MediaErrors.TooLarge(type.Kind, maxBytes);
        }

        return limited.BytesRead;
    }
}
