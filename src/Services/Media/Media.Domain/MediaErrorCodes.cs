namespace Media.Domain;

public static class MediaErrorCodes
{
    public const string UnsupportedMediaType = "unsupported_media_type";

    public const string MediaTooLarge = "media_too_large";

    public const string MediaNotFound = "media_not_found";

    public const string SubtitlesNotAllowed = "subtitles_not_allowed";

    public const string VideoNotSupported = "video_not_supported";

    public const string RetryLater = "retry_later";

    public const string InvalidValue = "invalid_value";
}
