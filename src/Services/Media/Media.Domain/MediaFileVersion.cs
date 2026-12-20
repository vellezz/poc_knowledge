namespace Media.Domain;

/// <summary>What a file was before it was replaced; its object stays in the storage, so it can come back.</summary>
public sealed class MediaFileVersion
{
    private MediaFileVersion()
    {
    }

    internal MediaFileVersion(string storageKey, MediaContentType contentType, long sizeBytes, string fileName, string replacedBy, DateTimeOffset replacedAt,
        int? durationSeconds)
    {
        DurationSeconds = durationSeconds;
        Id = Guid.CreateVersion7();
        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        FileName = fileName;
        ReplacedBy = replacedBy;
        ReplacedAt = replacedAt;
    }

    public Guid Id { get; private set; }

    public string StorageKey { get; private set; } = null!;

    public MediaContentType ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ReplacedBy { get; private set; } = null!;

    public DateTimeOffset ReplacedAt { get; private set; }

    /// <summary>How long the recording plays; null for what does not play and for versions made before it was kept.</summary>
    public int? DurationSeconds { get; private set; }
}
