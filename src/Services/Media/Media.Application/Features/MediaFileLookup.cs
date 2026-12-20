using Media.Application.Ports;
using Media.Domain;

namespace Media.Application.Features;

internal static class MediaFileLookup
{
    /// <summary>The file a code in a route names; a malformed code names no file.</summary>
    public static async Task<MediaFile?> FindByTextAsync(this IMediaFileRepository files, string code, CancellationToken ct)
        => MediaCode.TryParse(code, out var parsed) ? await files.FindAsync(parsed, ct) : null;

    public static async Task<MediaFile?> FindInBinByTextAsync(this IMediaFileRepository files, string code, CancellationToken ct)
        => MediaCode.TryParse(code, out var parsed) ? await files.FindInBinAsync(parsed, ct) : null;
}
