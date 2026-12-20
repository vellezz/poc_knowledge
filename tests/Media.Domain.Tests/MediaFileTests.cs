namespace Media.Domain.Tests;

public sealed class MediaFileTests
{
    private const long Megabyte = 1024 * 1024;
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly LanguageCode Polish = LanguageCode.Create("pl").Ok();
    private static readonly LanguageCode English = LanguageCode.Create("en").Ok();

    private static Result<MediaFile> Upload(string type, long size, string fileName = "plik.bin")
        => MediaFile.Upload(MediaCode.New(), "materials/M/plik-C.bin", MediaContentType.Create(type).Ok(), size, fileName, "editor-1", Now);

    [Fact]
    public void An_uploaded_file_keeps_its_key_and_its_code()
    {
        var code = MediaCode.New();

        var file = MediaFile.Upload(code, "materials/M/sen-C.png", MediaContentType.Create("image/png").Ok(), 1000, "sen.png", "editor-1", Now).Ok();

        file.Code.Should().Be(code);
        file.Kind.Should().Be(MediaKind.Image);
        file.StorageKey.Should().Be("materials/M/sen-C.png");
        file.SizeBytes.Should().Be(1000);
        file.OriginalFileName.Should().Be("sen.png");
        file.CreatedBy.Should().Be("editor-1");
        file.CreatedAt.Should().Be(Now);
        file.DeletedAt.Should().BeNull();
    }

    [Theory]
    [InlineData("image/png", 20 * Megabyte)]
    [InlineData("application/pdf", 50 * Megabyte)]
    [InlineData("audio/mpeg", 300 * Megabyte)]
    public void A_file_at_the_limit_of_its_kind_is_accepted(string type, long size)
    {
        Upload(type, size).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("image/png", 20 * Megabyte + 1)]
    [InlineData("application/pdf", 50 * Megabyte + 1)]
    [InlineData("audio/mpeg", 300 * Megabyte + 1)]
    public void A_file_over_the_limit_of_its_kind_is_too_large(string type, long size)
    {
        var failure = Upload(type, size).Failed();

        failure.Code.Should().Be(MediaErrorCodes.MediaTooLarge);
        failure.Kind.Should().Be(FailureKind.TooLarge);
    }

    [Theory]
    [InlineData(0, "a.png")]
    [InlineData(10, "")]
    [InlineData(10, " ")]
    public void An_empty_file_or_a_missing_file_name_is_invalid(long size, string fileName)
    {
        Upload("image/png", size, fileName).Failed().Code.Should().Be(Failure.ValidationFailedCode);
    }

    [Fact]
    public void The_alt_text_is_required_for_an_image()
    {
        var file = Upload("image/png", 10).Ok();

        var failure = file.SetTexts(Polish, " ", "podpis", null).Failed();

        failure.Code.Should().Be(Failure.ValidationFailedCode);
        failure.Errors.Should().ContainSingle(e => e.Field == "alt");
    }

    [Fact]
    public void The_alt_text_is_optional_for_audio()
    {
        var file = Upload("audio/mpeg", 10).Ok();

        file.SetTexts(Polish, null, null, "transkrypcja").IsSuccess.Should().BeTrue();
        file.Texts.Should().ContainSingle(t => t.Language == Polish && t.Transcript == "transkrypcja" && t.Alt == null);
    }

    [Theory]
    [InlineData(301, 1, 1, "alt")]
    [InlineData(1, 501, 1, "caption")]
    [InlineData(1, 1, 100_001, "transcript")]
    public void Texts_longer_than_their_limit_are_invalid(int alt, int caption, int transcript, string field)
    {
        var file = Upload("image/png", 10).Ok();

        var failure = file.SetTexts(Polish, new string('a', alt), new string('c', caption), new string('t', transcript)).Failed();

        failure.Errors.Should().ContainSingle(e => e.Field == field);
    }

    [Fact]
    public void Setting_texts_again_replaces_them_for_that_language_only()
    {
        var file = Upload("image/png", 10).Ok();
        file.SetTexts(Polish, "alt pl", null, null);
        file.SetTexts(English, "alt en", null, null);

        file.SetTexts(Polish, "nowy alt", "podpis", null);

        file.Texts.Should().HaveCount(2);
        file.Texts.Single(t => t.Language == Polish).Should().Match<MediaFileText>(t => t.Alt == "nowy alt" && t.Caption == "podpis");
        file.Texts.Single(t => t.Language == English).Alt.Should().Be("alt en");
    }

    [Fact]
    public void Subtitles_are_not_allowed_for_an_image()
    {
        var image = Upload("image/png", 10).Ok();

        image.SetSubtitles(Polish, 100).Failed().Code.Should().Be(MediaErrorCodes.SubtitlesNotAllowed);
    }

    [Fact]
    public void Subtitles_over_2_MB_are_too_large()
    {
        var audio = Upload("audio/mpeg", 10).Ok();

        audio.SetSubtitles(Polish, 2 * Megabyte + 1).Failed().Code.Should().Be(MediaErrorCodes.MediaTooLarge);
        audio.SetSubtitles(Polish, 2 * Megabyte).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Subtitles_are_kept_next_to_the_file_per_language()
    {
        var audio = Upload("audio/mpeg", 10).Ok();

        audio.SetSubtitles(Polish, 100);

        audio.Texts.Single(t => t.Language == Polish).SubtitlesStorageKey.Should().Be("materials/M/plik-C.pl.vtt");
    }

    [Fact]
    public void Removing_texts_removes_the_subtitles_of_that_language()
    {
        var audio = Upload("audio/mpeg", 10).Ok();
        audio.SetSubtitles(Polish, 100);

        audio.RemoveTexts(Polish).IsSuccess.Should().BeTrue();

        audio.Texts.Should().BeEmpty();
    }

    [Fact]
    public void Removing_texts_or_subtitles_that_do_not_exist_is_not_found()
    {
        var audio = Upload("audio/mpeg", 10).Ok();
        audio.SetTexts(Polish, null, "podpis", null);

        audio.RemoveTexts(English).Failed().Kind.Should().Be(FailureKind.NotFound);
        audio.RemoveSubtitles(Polish).Failed().Kind.Should().Be(FailureKind.NotFound);
    }

    [Fact]
    public void Removing_subtitles_keeps_the_texts()
    {
        var audio = Upload("audio/mpeg", 10).Ok();
        audio.SetTexts(Polish, null, "podpis", null);
        audio.SetSubtitles(Polish, 100);

        audio.RemoveSubtitles(Polish).IsSuccess.Should().BeTrue();

        audio.Texts.Single().Should().Match<MediaFileText>(t => t.Caption == "podpis" && t.SubtitlesStorageKey == null);
    }

    [Fact]
    public void A_deleted_file_records_when()
    {
        var file = Upload("image/png", 10).Ok();

        file.Delete(Now.AddHours(1));

        file.DeletedAt.Should().Be(Now.AddHours(1));
    }

    [Theory]
    [InlineData("Głęboki sen.png", "Głęboki sen.png")]
    [InlineData(" Głęboki sen ", "Głęboki sen.png")]
    [InlineData("wersja 1.2", "wersja 1.2.png")]
    [InlineData("SEN.PNG", "SEN.PNG")]
    public void A_new_name_keeps_the_extension(string given, string expected)
    {
        var file = MediaFile.Upload(MediaCode.New(), "shared/sen.png", MediaContentType.FromStored("image/png"), 3, "sen.png", "redaktor-1", DateTimeOffset.UtcNow).Ok();

        file.Rename(given).IsSuccess.Should().BeTrue();

        file.OriginalFileName.Should().Be(expected);
    }

    [Fact]
    public void A_name_that_is_empty_or_too_long_is_refused_and_a_video_is_not_replaced()
    {
        var file = MediaFile.Upload(MediaCode.New(), "shared/sen.png", MediaContentType.FromStored("image/png"), 3, "sen.png", "redaktor-1", DateTimeOffset.UtcNow).Ok();
        var video = MediaFile.RegisterVideo(
            MediaCode.New(), "shared/film.mp4", MediaContentType.FromStored("video/mp4"), 3, 10, "film.mp4", "redaktor-1", "1", DateTimeOffset.UtcNow).Ok();

        file.Rename("  ").IsSuccess.Should().BeFalse();
        file.Rename(new string('a', MediaLimits.FileNameMaxLength)).IsSuccess.Should().BeFalse();
        file.OriginalFileName.Should().Be("sen.png");
        video.RefuseReplacement(MediaContentType.FromStored("video/mp4")).Should().NotBeNull();
    }
}
