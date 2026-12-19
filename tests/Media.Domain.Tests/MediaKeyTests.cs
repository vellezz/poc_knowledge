namespace Media.Domain.Tests;

public sealed class MediaKeyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Content = Guid.Parse("6f9619ff-8b86-d011-b42d-00cf4fc964ff");
    private static readonly Guid Course = Guid.Parse("0193a1f0-0000-7000-8000-000000000001");
    private static readonly MediaFolder Folder = MediaFolder.Create(Content, null, Now).Ok();
    private static readonly MediaCode Code = MediaCode.New();

    [Theory]
    [InlineData("Oddech 4-7-8.PNG", "image/png", "oddech-4-7-8-{C}.png")]
    [InlineData("Zażółć gęślą jaźń.jpeg", "image/jpeg", "zazolc-gesla-jazn-{C}.jpg")]
    [InlineData("../../etc/passwd", "application/pdf", "passwd-{C}.pdf")]
    [InlineData("C:\\zdjecia\\sen.png", "image/png", "sen-{C}.png")]
    [InlineData("😀😀.png", "image/png", "image-{C}.png")]
    [InlineData(null, "audio/mpeg", "audio-{C}.mp3")]
    [InlineData("Film.MOV", "video/quicktime", "film-{C}.mov")]
    [InlineData("film.mp4", "video/mp4", "film-{C}.mp4")]
    [InlineData("🎬.webm", "video/webm", "video-{C}.webm")]
    public void A_key_is_readable_safe_and_unique(string? name, string type, string expected)
    {
        MediaKey.ForFile(Folder, name, MediaContentType.Create(type).Ok(), Code).Should()
            .Be($"materials/{Content}/{expected.Replace("{C}", Code.Value, StringComparison.Ordinal)}");
    }

    [Fact]
    public void A_name_is_cut_to_60_characters()
    {
        var key = MediaKey.ForFile(Folder, new string('a', 251) + ".png", MediaContentType.Create("image/png").Ok(), Code);

        key.Should().Be($"materials/{Content}/{new string('a', 60)}-{Code}.png");
        MediaKey.Subtitles(key, LanguageCode.Create("pl").Ok()).Length.Should().BeLessThanOrEqualTo(MediaKey.MaxLength);
    }

    [Fact]
    public void A_folder_comes_from_the_content_or_the_course_or_is_shared_by_month()
    {
        MediaFolder.Create(Content, null, Now).Ok().Value.Should().Be($"materials/{Content}");
        MediaFolder.Create(null, Course, Now).Ok().Value.Should().Be($"courses/{Course}");
        MediaFolder.Create(null, null, Now).Ok().Value.Should().Be("shared/2026/12");
    }

    [Fact]
    public void A_content_and_a_course_together_are_invalid()
    {
        var failure = MediaFolder.Create(Content, Course, Now).Failed();

        failure.Code.Should().Be(Failure.ValidationFailedCode);
        failure.Errors.Should().ContainSingle(e => e.Field == "courseId");
    }

    [Fact]
    public void Subtitles_and_the_converted_file_lie_next_to_the_file()
    {
        var polish = LanguageCode.Create("pl").Ok();

        MediaKey.Subtitles("materials/M/sen-C.mp3", polish).Should().Be("materials/M/sen-C.pl.vtt");
        MediaKey.Converted("materials/M/sen-C.mp3").Should().Be("materials/M/sen-C.converted.mp4");
        MediaKey.Subtitles("files/C", polish).Should().Be("files/C.pl.vtt");
    }
}
