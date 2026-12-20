namespace Media.Domain;

public static class MediaLimits
{
    private const long Megabyte = 1024 * 1024;

    public const long SubtitlesMaxBytes = 2 * Megabyte;

    public const long LargestFileBytes = 300 * Megabyte;

    public const int FileNameMaxLength = 255;

    public const int AltMaxLength = 300;

    public const int CaptionMaxLength = 500;

    public const int TranscriptMaxLength = 100_000;

    public const int AuthorMaxLength = 200;

    public const int SourceMaxLength = 500;

    public const int LicenseMaxLength = 100;

    public const int MaxLabels = 20;

    /// <summary>How many earlier versions of a file are kept.</summary>
    public const int MaxVersions = 10;

    public const int MaxDurationSeconds = 24 * 60 * 60;

    public static long MaxBytes(MediaKind kind) => kind switch
    {
        MediaKind.Image => 20 * Megabyte,
        MediaKind.Attachment => 50 * Megabyte,
        MediaKind.Audio => LargestFileBytes,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
