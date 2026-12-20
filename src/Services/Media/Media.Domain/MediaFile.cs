using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A file of the registry: an object in the storage under <see cref="StorageKey"/> with its texts per language.
/// A video lives in Vimeo and has no object; its key still gives the folder and the name of its subtitles.</summary>
public sealed class MediaFile : Entity<Guid>
{
    private readonly List<MediaFileText> _texts = [];
    private readonly List<MediaFileLabel> _labels = [];
    private readonly List<MediaFileVersion> _versions = [];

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

    /// <summary>Set for a file in the bin: readers no longer get it, its objects wait for it to be restored or removed for good.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    public string? DeletedBy { get; private set; }

    public IReadOnlyList<MediaFileText> Texts => _texts;

    public IReadOnlyList<MediaFileLabel> Labels => _labels;

    /// <summary>What the file was before each replacement, newest first.</summary>
    public IReadOnlyList<MediaFileVersion> Versions => [.. _versions.OrderByDescending(v => v.ReplacedAt)];

    /// <summary>Who made the picture or the recording.</summary>
    public string? Author { get; private set; }

    /// <summary>Where the file comes from: an agency, an address, an archive.</summary>
    public string? Source { get; private set; }

    public string? License { get; private set; }

    /// <summary>The last day the file may be shown; null when the rights do not end.</summary>
    public DateOnly? RightsExpireOn { get; private set; }

    public double? FocalX { get; private set; }

    public double? FocalY { get; private set; }

    /// <summary>The length of a recording as the editor's browser measured it; null when it was not measured.</summary>
    public int? DurationSeconds { get; private set; }

    /// <summary>Null for a file that lives in the storage.</summary>
    public VimeoAsset? Vimeo { get; private set; }

    /// <summary>Whether a reader can get the file.</summary>
    public bool IsReady => Vimeo is null or { State: VimeoState.Ready };

    public static Result<MediaFile> Upload(
        MediaCode code, string storageKey, MediaContentType type, long sizeBytes, string? originalFileName, string createdBy, DateTimeOffset now,
        int? durationSeconds = null)
    {
        if (Refuse(type, sizeBytes, MediaLimits.MaxBytes(type.Kind), originalFileName) is { } refusal) return refusal;
        if (RefuseDuration(durationSeconds) is { } invalid) return invalid;
        return new MediaFile(code, storageKey, type, sizeBytes, originalFileName!, createdBy, now) { DurationSeconds = type.Kind == MediaKind.Audio ? durationSeconds : null };
    }

    /// <summary>A video the editor sends straight to Vimeo, where it has been created as <paramref name="videoId"/>.</summary>
    public static Result<MediaFile> RegisterVideo(
        MediaCode code, string storageKey, MediaContentType type, long sizeBytes, long maxBytes, string? originalFileName, string createdBy, string videoId,
        DateTimeOffset now, int? durationSeconds = null)
    {
        if (RefuseVideo(type, sizeBytes, maxBytes, originalFileName) is { } refusal) return refusal;
        if (RefuseDuration(durationSeconds) is { } invalid) return invalid;
        return new MediaFile(code, storageKey, type, sizeBytes, originalFileName!, createdBy, now)
        {
            Vimeo = new VimeoAsset(videoId, VimeoState.Uploading, now), DurationSeconds = durationSeconds,
        };
    }

    /// <summary>Why a video cannot be registered, or null; asked before the video is created in Vimeo.</summary>
    public static Failure? RefuseVideo(MediaContentType type, long sizeBytes, long maxBytes, string? originalFileName)
        => type.Kind != MediaKind.Video ? MediaErrors.UnsupportedMediaType(type.Value) : Refuse(type, sizeBytes, maxBytes, originalFileName);

    /// <summary>The name keeps its extension, also when it was left out.</summary>
    public Result Rename(string? name)
    {
        name = name?.Trim();
        var extension = Path.GetExtension(OriginalFileName);
        if (!string.IsNullOrEmpty(name) && !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name += extension;
        if (RefuseName(name) is { } refusal) return refusal;

        OriginalFileName = name!;
        return Result.Success();
    }

    /// <summary>Why a file of this type cannot take the place of the present one, or null; asked before the new file is stored.</summary>
    public Failure? RefuseReplacement(MediaContentType type)
    {
        if (Kind == MediaKind.Video) return MediaErrors.VideoNotReplaceable();
        return type.Kind != Kind ? MediaErrors.OtherKind() : null;
    }

    /// <summary>Another file under the same code; the texts and the subtitles stay, and what the file was becomes its newest version.
    /// Gives the keys of the versions that fell out of the history; the caller removes their objects.</summary>
    public Result<IReadOnlyList<string>> Replace(
        string storageKey, MediaContentType type, long sizeBytes, string replacedBy, DateTimeOffset now, int? durationSeconds = null)
    {
        if (RefuseReplacement(type) is { } refusal) return refusal;
        if (Refuse(type, sizeBytes, MediaLimits.MaxBytes(type.Kind), OriginalFileName) is { } invalid) return invalid;
        if (RefuseDuration(durationSeconds) is { } invalidDuration) return invalidDuration;

        KeepAsVersion(replacedBy, now);
        Become(storageKey, type, sizeBytes, durationSeconds);
        List<MediaFileVersion> dropped = [.. Versions.Skip(MediaLimits.MaxVersions)];
        _versions.RemoveAll(dropped.Contains);
        return dropped.ConvertAll(v => v.StorageKey);
    }

    /// <summary>An earlier version takes the place of the present file, which becomes the newest version.</summary>
    public Result RestoreVersion(Guid versionId, string restoredBy, DateTimeOffset now)
    {
        if (_versions.Find(v => v.Id == versionId) is not { } version) return MediaErrors.VersionNotFound();

        _versions.Remove(version);
        KeepAsVersion(restoredBy, now);
        Become(version.StorageKey, version.ContentType, version.SizeBytes, version.DurationSeconds);
        return Result.Success();
    }

    public Result ChangeLabels(IReadOnlyCollection<MediaLabel> add, IReadOnlyCollection<MediaLabel> remove)
    {
        _labels.RemoveAll(l => remove.Contains(l.Name));
        foreach (var label in add.Distinct())
        {
            if (!_labels.Exists(l => l.Name == label)) _labels.Add(new MediaFileLabel(label));
        }

        if (_labels.Count > MediaLimits.MaxLabels)
            return Failure.Validation(Invalid("labels", $"Plik ma najwyżej {MediaLimits.MaxLabels} etykiet."));
        return Result.Success();
    }

    public Result SetRights(string? author, string? source, string? license, DateOnly? expireOn)
    {
        author = Normalize(author);
        source = Normalize(source);
        license = Normalize(license);

        List<ValidationError> errors = [];
        if (author?.Length > MediaLimits.AuthorMaxLength) errors.Add(Invalid("author", $"Autor ma najwyżej {MediaLimits.AuthorMaxLength} znaków."));
        if (source?.Length > MediaLimits.SourceMaxLength) errors.Add(Invalid("source", $"Źródło ma najwyżej {MediaLimits.SourceMaxLength} znaków."));
        if (license?.Length > MediaLimits.LicenseMaxLength) errors.Add(Invalid("license", $"Licencja ma najwyżej {MediaLimits.LicenseMaxLength} znaków."));
        if (errors.Count > 0) return Failure.Validation(errors);

        Author = author;
        Source = source;
        License = license;
        RightsExpireOn = expireOn;
        return Result.Success();
    }

    /// <summary>Null takes the point away.</summary>
    public Result SetFocalPoint(FocalPoint? point)
    {
        if (Kind != MediaKind.Image) return Failure.Validation(Invalid("focalPoint", "Punkt skupienia ma tylko obraz."));

        FocalX = point?.X;
        FocalY = point?.Y;
        return Result.Success();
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
        if (Kind is not (MediaKind.Audio or MediaKind.Video)) return MediaErrors.SubtitlesNotAllowed();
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

    /// <summary>Into the bin.</summary>
    public void Delete(DateTimeOffset now, string? deletedBy = null)
    {
        DeletedAt = now;
        DeletedBy = deletedBy;
    }

    /// <summary>Out of the bin.</summary>
    public void Restore()
    {
        DeletedAt = null;
        DeletedBy = null;
    }

    /// <summary>The keys of every object the file may have in the storage; some may have no object.</summary>
    public IEnumerable<string> StorageKeys()
        => [.. ContentKeys(), .. _versions.Select(v => v.StorageKey), .. _texts.Select(t => t.SubtitlesStorageKey).OfType<string>()];

    /// <summary>The keys of the file itself, without its subtitles.</summary>
    public IReadOnlyList<string> ContentKeys() => Vimeo is null ? [StorageKey] : [StorageKey, MediaKey.Converted(StorageKey)];

    /// <summary>The stored audio waits for the worker, which turns it into a video and sends it to Vimeo.</summary>
    public void SendToVimeo(DateTimeOffset now) => Vimeo = new VimeoAsset(null, VimeoState.Pending, now);

    /// <summary>Remembered before the file is sent, so a broken attempt can be cleaned up.</summary>
    public void VimeoUploadStarted(string videoId) => InVimeo.Started(videoId);

    public void VimeoProcessing(DateTimeOffset nextCheckAt) => InVimeo.Processing(nextCheckAt);

    public void VimeoReady() => InVimeo.Finish(VimeoState.Ready);

    public void VimeoFailed() => InVimeo.Finish(VimeoState.Failed);

    public void RetryVimeoAt(DateTimeOffset nextCheckAt, bool countsAsAttempt) => InVimeo.RetryAt(nextCheckAt, countsAsAttempt);

    private void KeepAsVersion(string by, DateTimeOffset now)
        => _versions.Add(new MediaFileVersion(StorageKey, ContentType, SizeBytes, OriginalFileName, by, now, DurationSeconds));

    private void Become(string storageKey, MediaContentType type, long sizeBytes, int? durationSeconds)
    {
        if (type != ContentType) OriginalFileName = Path.ChangeExtension(OriginalFileName, type.Extension);
        StorageKey = storageKey;
        ContentType = type;
        SizeBytes = sizeBytes;
        DurationSeconds = type.Kind == MediaKind.Audio ? durationSeconds : null;
        (FocalX, FocalY) = (null, null); // it was a place in the picture that is no longer here
        Vimeo = null;
    }

    private static Failure? RefuseDuration(int? seconds)
        => seconds is <= 0 or > MediaLimits.MaxDurationSeconds
            ? Failure.Validation(Invalid("durationSeconds", $"Długość nagrania to od 1 do {MediaLimits.MaxDurationSeconds} sekund."))
            : null;

    private VimeoAsset InVimeo => Vimeo ?? throw new InvalidOperationException($"Plik '{Code}' nie jest w Vimeo.");

    private static Failure? Refuse(MediaContentType type, long sizeBytes, long maxBytes, string? originalFileName)
    {
        if (sizeBytes <= 0) return Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.InvalidValue, "Plik jest pusty."));
        if (RefuseName(originalFileName) is { } invalidName) return invalidName;
        if (sizeBytes > maxBytes) return MediaErrors.TooLarge(type.Kind, maxBytes);
        return null;
    }

    private static Failure? RefuseName(string? name)
        => string.IsNullOrWhiteSpace(name) || name.Length > MediaLimits.FileNameMaxLength
            ? Failure.Validation(Invalid("fileName", $"Nazwa pliku jest wymagana i ma najwyżej {MediaLimits.FileNameMaxLength} znaków."))
            : null;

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
