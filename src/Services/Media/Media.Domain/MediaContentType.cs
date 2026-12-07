using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A content type the registry accepts, normalised (no parameters, lower case); it decides the kind of the file.</summary>
public readonly record struct MediaContentType
{
    private static readonly Dictionary<string, MediaKind> Allowed = new(StringComparer.Ordinal)
    {
        ["image/jpeg"] = MediaKind.Image,
        ["image/png"] = MediaKind.Image,
        ["image/webp"] = MediaKind.Image,
        ["image/gif"] = MediaKind.Image,
        ["image/svg+xml"] = MediaKind.Image,
        ["audio/mpeg"] = MediaKind.Audio,
        ["audio/mp4"] = MediaKind.Audio,
        ["audio/aac"] = MediaKind.Audio,
        ["audio/ogg"] = MediaKind.Audio,
        ["audio/wav"] = MediaKind.Audio,
        ["application/pdf"] = MediaKind.Attachment,
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = MediaKind.Attachment,
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = MediaKind.Attachment,
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = MediaKind.Attachment,
    };

    private MediaContentType(string value, MediaKind kind)
    {
        Value = value;
        Kind = kind;
    }

    public string Value { get; }

    public MediaKind Kind { get; }

    public static Result<MediaContentType> Create(string? declared)
    {
        var value = declared?.Split(';')[0].Trim().ToLowerInvariant();
        if (value is null || !Allowed.TryGetValue(value, out var kind)) return MediaErrors.UnsupportedMediaType(declared);
        return new MediaContentType(value, kind);
    }

    public static MediaContentType FromStored(string value) => new(value, Allowed[value]);

    public override string ToString() => Value;
}
