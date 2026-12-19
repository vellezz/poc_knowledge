using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A file of the registry: an object in the storage under <see cref="StorageKey"/> with its texts per language.</summary>
public sealed class MediaFile : Entity<Guid>
{
    private readonly List<MediaFileText> _texts = [];

    private MediaFile()
    {
    }

    private MediaFile(MediaCode code, string storageKey, MediaContentType type, long sizeBytes, string originalFileName, string createdBy, DateTimeOffset now)
        : base(code.Id)
    {
        Kind = type.Kind;
        ContentType = type;
        SizeBytes = sizeBytes;
        StorageKey = storageKey;
        OriginalFileName = originalFileName;
        CreatedBy = createdBy;
        CreatedAt = now;
    }

    public MediaCode Code => MediaCode.FromId(Id);

    public MediaKind Kind { get; private set; }

    public MediaContentType ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public string StorageKey { get; private set; } = null!;

    public string OriginalFileName { get; private set; } = null!;

    public string CreatedBy { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyList<MediaFileText> Texts => _texts;

    public static Result<MediaFile> Upload(
        MediaCode code, string storageKey, MediaContentType type, long sizeBytes, string? originalFileName, string createdBy, DateTimeOffset now)
    {
        if (sizeBytes <= 0) return Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.InvalidValue, "Plik jest pusty."));
        if (string.IsNullOrWhiteSpace(originalFileName) || originalFileName.Length > MediaLimits.FileNameMaxLength)
            return Failure.Validation(ValidationError.ForField("fileName", MediaErrorCodes.InvalidValue,
                $"Nazwa pliku jest wymagana i ma najwyżej {MediaLimits.FileNameMaxLength} znaków."));
        if (sizeBytes > MediaLimits.MaxBytes(type.Kind)) return MediaErrors.TooLarge(type.Kind, MediaLimits.MaxBytes(type.Kind));

        return new MediaFile(code, storageKey, type, sizeBytes, originalFileName, createdBy, now);
    }

    public Result SetTexts(LanguageCode language, string? alt, string? caption, string? transcript)
    {
        alt = Normalize(alt);
        caption = Normalize(caption);
        transcript = Normalize(transcript);

        List<ValidationError> errors = [];
        if (Kind == MediaKind.Image && alt is null) errors.Add(Invalid("alt", "Tekst alternatywny obrazu jest wymagany."));
        if (alt?.Length > MediaLimits.AltMaxLength) errors.Add(Invalid("alt", $"Tekst alternatywny ma najwyżej {MediaLimits.AltMaxLength} znaków."));
        if (caption?.Length > MediaLimits.CaptionMaxLength) errors.Add(Invalid("caption", $"Podpis ma najwyżej {MediaLimits.CaptionMaxLength} znaków."));
        if (transcript?.Length > MediaLimits.TranscriptMaxLength) errors.Add(Invalid("transcript", $"Transkrypcja ma najwyżej {MediaLimits.TranscriptMaxLength} znaków."));
        if (errors.Count > 0) return Failure.Validation(errors);

        TextsFor(language).Describe(alt, caption, transcript);
        return Result.Success();
    }

    public Result RemoveTexts(LanguageCode language)
    {
        if (Find(language) is not { } texts) return MediaErrors.TextsNotFound(language);

        _texts.Remove(texts);
        return Result.Success();
    }

    /// <summary>The caller stores the object under the key the texts of the language have afterwards; replaced subtitles keep their key.</summary>
    public Result SetSubtitles(LanguageCode language, long sizeBytes)
    {
        if (Kind != MediaKind.Audio) return MediaErrors.SubtitlesNotAllowed();
        if (sizeBytes <= 0) return Failure.Validation(ValidationError.ForField("subtitles", MediaErrorCodes.InvalidValue, "Napisy są puste."));
        if (sizeBytes > MediaLimits.SubtitlesMaxBytes) return MediaErrors.SubtitlesTooLarge();

        var texts = TextsFor(language);
        texts.AttachSubtitles(texts.SubtitlesStorageKey ?? MediaKey.Subtitles(StorageKey, language));
        return Result.Success();
    }

    public Result RemoveSubtitles(LanguageCode language)
    {
        if (Find(language) is not { SubtitlesStorageKey: not null } texts) return MediaErrors.SubtitlesNotFound(language);

        texts.DetachSubtitles();
        return Result.Success();
    }

    public string? SubtitlesKey(LanguageCode language) => Find(language)?.SubtitlesStorageKey;

    public void Delete(DateTimeOffset now) => DeletedAt = now;

    private MediaFileText TextsFor(LanguageCode language)
    {
        if (Find(language) is { } existing) return existing;

        var texts = new MediaFileText(language);
        _texts.Add(texts);
        return texts;
    }

    private MediaFileText? Find(LanguageCode language) => _texts.Find(t => t.Language == language);

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ValidationError Invalid(string field, string message) => ValidationError.ForField(field, MediaErrorCodes.InvalidValue, message);
}
