namespace Media.Domain;

/// <summary>The texts of a file in one language: alt text, caption, transcript and an optional WebVTT subtitles object.</summary>
public sealed class MediaFileText
{
    private MediaFileText()
    {
    }

    internal MediaFileText(LanguageCode language) => Language = language;

    public LanguageCode Language { get; private set; }

    public string? Alt { get; private set; }

    public string? Caption { get; private set; }

    public string? Transcript { get; private set; }

    public string? SubtitlesStorageKey { get; private set; }

    internal void Describe(string? alt, string? caption, string? transcript)
    {
        Alt = alt;
        Caption = caption;
        Transcript = transcript;
    }

    internal void AttachSubtitles(string storageKey) => SubtitlesStorageKey = storageKey;

    internal void DetachSubtitles() => SubtitlesStorageKey = null;
}
