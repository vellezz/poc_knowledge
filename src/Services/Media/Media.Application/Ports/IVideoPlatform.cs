using Media.Domain;

namespace Media.Application.Ports;

/// <summary>Vimeo. It names its videos itself, wants their size up front and processes them in the background, so it is not a storage.</summary>
public interface IVideoPlatform
{
    bool Enabled { get; }

    /// <summary>The video carries the code of its file, so that it can be told whose it is in the account itself.</summary>
    Task<VideoUpload> CreateAsync(MediaCode code, string title, long sizeBytes, CancellationToken ct);

    Task UploadAsync(Uri uploadUrl, Stream content, long sizeBytes, CancellationToken ct);

    Task<VideoStatus> GetStatusAsync(string videoId, CancellationToken ct);

    /// <summary>Null when no link can be given now; the reason is in the log.</summary>
    Task<VideoLink?> GetLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct);

    /// <summary>Deleting a video that is not there is not an error.</summary>
    Task DeleteAsync(string videoId, CancellationToken ct);
}

public enum VideoStatus
{
    Uploading,

    Processing,

    Ready,

    Failed,

    Missing,
}

public enum VideoLinkKind
{
    Stream,

    SmallestFile,

    File,
}

/// <summary>A created video with the tus address its file is sent to.</summary>
public sealed record VideoUpload(string VideoId, Uri UploadUrl);

public sealed record VideoLink(Uri Url, string ContentType, long? SizeBytes, DateTimeOffset ExpiresAt);

/// <summary>The platform does not answer or has used up its limit of calls; nothing is wrong with the video.</summary>
public sealed class VideoPlatformBusyException(DateTimeOffset retryAt, Exception? cause = null)
    : Exception($"Platforma wideo jest niedostępna; następna próba po {retryAt:O}.", cause)
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}
