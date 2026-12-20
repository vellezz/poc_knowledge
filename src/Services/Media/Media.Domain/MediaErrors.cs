using Media.Domain.BuildingBlocks;

namespace Media.Domain;

public static class MediaErrors
{
    public static Failure UnsupportedMediaType(string? declared)
        => Failure.Validation(ValidationError.ForField("contentType", MediaErrorCodes.UnsupportedMediaType,
            $"Typ '{declared}' nie jest dozwolony: obrazy JPEG, PNG, WebP, GIF, SVG, audio MPEG, MP4, AAC, OGG, WAV, załączniki PDF i OOXML; wideo MP4, MOV i WebM rejestruje się osobno."))
            with { Code = MediaErrorCodes.UnsupportedMediaType };

    public static Failure TooLarge(MediaKind kind, long maxBytes)
        => Failure.TooLarge(MediaErrorCodes.MediaTooLarge, $"Plik rodzaju {kind.ToString().ToLowerInvariant()} może mieć najwyżej {maxBytes} bajtów.");

    public static Failure SubtitlesTooLarge()
        => Failure.TooLarge(MediaErrorCodes.MediaTooLarge, $"Napisy mogą mieć najwyżej {MediaLimits.SubtitlesMaxBytes} bajtów.");

    public static Failure SubtitlesNotWebVtt(string? declared)
        => Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.UnsupportedMediaType, $"Napisy muszą mieć typ text/vtt, a mają '{declared}'."))
            with { Code = MediaErrorCodes.UnsupportedMediaType };

    public static Failure FilePartMissing()
        => Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.InvalidValue, "Żądanie multipart musi mieć część 'file' z plikiem."));

    public static Failure VideoNotReplaceable()
        => Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.UnsupportedMediaType, "Filmu nie można zastąpić; wgraj nowy i wstaw go w materiale."))
            with { Code = MediaErrorCodes.UnsupportedMediaType };

    public static Failure OtherKind()
        => Failure.Validation(ValidationError.ForField("file", MediaErrorCodes.UnsupportedMediaType, "Plik można zastąpić tylko plikiem tego samego rodzaju."))
            with { Code = MediaErrorCodes.UnsupportedMediaType };

    public static Failure AmbiguousFolder()
        => Failure.Validation(ValidationError.ForField("courseId", MediaErrorCodes.InvalidValue, "Plik wgrywa się dla materiału albo dla kursu, nie dla obu naraz."));

    public static Failure SubtitlesNotAllowed()
        => Failure.Validation(ValidationError.ForField("subtitles", MediaErrorCodes.SubtitlesNotAllowed, "Napisy można dodać tylko do audio i wideo."))
            with { Code = MediaErrorCodes.SubtitlesNotAllowed };

    public static Failure NotFound(string code) => Failure.NotFound($"Plik '{code}' nie istnieje.") with { Code = MediaErrorCodes.MediaNotFound };

    public static Failure VersionNotFound() => Failure.NotFound("Plik nie ma takiej wcześniejszej wersji.");

    public static Failure NotInBin(string code) => Failure.NotFound($"W koszu nie ma pliku '{code}'.") with { Code = MediaErrorCodes.MediaNotFound };

    public static Failure VideoNotSupported()
        => Failure.Validation(ValidationError.ForField("contentType", MediaErrorCodes.VideoNotSupported, "To wdrożenie nie obsługuje wideo: Vimeo nie jest skonfigurowane."))
            with { Code = MediaErrorCodes.VideoNotSupported };

    public static Failure VideoPlatformBusy() => Failure.Unavailable(MediaErrorCodes.RetryLater, "Vimeo chwilowo nie przyjmuje filmów; spróbuj ponownie za chwilę.");

    public static Failure ContentNotFound() => Failure.NotFound("Plik nie istnieje.") with { Code = MediaErrorCodes.MediaNotFound };

    public static Failure AddressRefused() => Failure.Forbidden("Adres pliku wygasł albo ma zły podpis.");

    public static Failure TextsNotFound(LanguageCode language) => Failure.NotFound($"Plik nie ma tekstów w języku '{language}'.");

    public static Failure SubtitlesNotFound(LanguageCode language) => Failure.NotFound($"Plik nie ma napisów w języku '{language}'.");
}
