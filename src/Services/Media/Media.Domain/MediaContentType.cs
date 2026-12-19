using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A content type the registry accepts, normalised (no parameters, lower case); it decides the kind of the file.</summary>
public readonly record struct MediaContentType
{
    private static readonly Dictionary<string, (MediaKind Kind, string Extension)> Allowed = new(StringComparer.Ordinal)
    {
        ["image/jpeg"] = (MediaKind.Image, ".jpg"),
        ["image/png"] = (MediaKind.Image, ".png"),
        ["image/webp"] = (MediaKind.Image, ".webp"),
        ["image/gif"] = (MediaKind.Image, ".gif"),
        ["image/svg+xml"] = (MediaKind.Image, ".svg"),
        ["audio/mpeg"] = (MediaKind.Audio, ".mp3"),
        ["audio/mp4"] = (MediaKind.Audio, ".m4a"),
        ["audio/aac"] = (MediaKind.Audio, ".aac"),
        ["audio/ogg"] = (MediaKind.Audio, ".ogg"),
        ["audio/wav"] = (MediaKind.Audio, ".wav"),
        ["video/mp4"] = (MediaKind.Video, ".mp4"),
        ["video/quicktime"] = (MediaKind.Video, ".mov"),
        ["video/webm"] = (MediaKind.Video, ".webm"),
        ["application/pdf"] = (MediaKind.Attachment, ".pdf"),
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = (MediaKind.Attachment, ".docx"),
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = (MediaKind.Attachment, ".xlsx"),
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = (MediaKind.Attachment, ".pptx"),
    };

    private MediaContentType(string value, MediaKind kind, string extension)
    {
        Value = value;
        Kind = kind;
        Extension = extension;
    }

    public string Value { get; }

    public MediaKind Kind { get; }

    /// <summary>The extension of a stored file of this type, with its dot.</summary>
    public string Extension { get; }

    public static Result<MediaContentType> Create(string? declared)
    {
        var value = declared?.Split(';')[0].Trim().ToLowerInvariant();
        if (value is null || !Allowed.TryGetValue(value, out var known)) return MediaErrors.UnsupportedMediaType(declared);
        return new MediaContentType(value, known.Kind, known.Extension);
    }

    public static MediaContentType FromStored(string value) => new(value, Allowed[value].Kind, Allowed[value].Extension);

    public override string ToString() => Value;
}
