namespace Media.Domain.Tests;

public sealed class VimeoAssetTests
{
    private const long MaxBytes = 1000;
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly LanguageCode Polish = LanguageCode.Create("pl").Ok();

    private static Result<MediaFile> Video(long size = 10, string fileName = "film.mp4")
        => MediaFile.RegisterVideo(MediaCode.New(), "materials/M/film-C.mp4", MediaContentType.Create("video/mp4").Ok(), size, MaxBytes, fileName, "editor-1", "v1", Now);

    private static MediaFile File(string type)
        => MediaFile.Upload(MediaCode.New(), "materials/M/plik-C.bin", MediaContentType.Create(type).Ok(), 10, "plik", "editor-1", Now).Ok();

    [Fact]
    public void A_file_of_the_storage_is_ready_at_once()
    {
        File("audio/mpeg").Should().Match<MediaFile>(f => f.IsReady && f.Vimeo == null);
    }

    [Fact]
    public void A_registered_video_waits_for_its_upload()
    {
        var video = Video().Ok();

        video.Kind.Should().Be(MediaKind.Video);
        video.IsReady.Should().BeFalse();
        video.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v1" && v.State == VimeoState.Uploading && v.NextCheckAt == Now && v.Attempts == 0);
    }

    [Fact]
    public void A_video_is_limited_by_the_configured_size()
    {
        Video(MaxBytes).IsSuccess.Should().BeTrue();
        Video(MaxBytes + 1).Failed().Code.Should().Be(MediaErrorCodes.MediaTooLarge);
        Video(0).Failed().Kind.Should().Be(FailureKind.Validation);
        Video(fileName: " ").Failed().Kind.Should().Be(FailureKind.Validation);
    }

    [Fact]
    public void Audio_sent_to_vimeo_goes_from_pending_to_ready()
    {
        var audio = File("audio/mpeg");

        audio.SendToVimeo(Now);
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == null && v.State == VimeoState.Pending && v.NextCheckAt == Now);
        audio.IsReady.Should().BeFalse();

        audio.VimeoUploadStarted("v2");
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v2" && v.State == VimeoState.Pending);

        audio.VimeoProcessing(Now.AddSeconds(30));
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Processing && v.NextCheckAt == Now.AddSeconds(30));

        audio.VimeoReady();
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v2" && v.State == VimeoState.Ready && v.NextCheckAt == null);
        audio.IsReady.Should().BeTrue();
    }

    [Fact]
    public void A_failed_file_is_not_checked_again()
    {
        var video = Video().Ok();

        video.VimeoFailed();

        video.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Failed && v.NextCheckAt == null);
        video.IsReady.Should().BeFalse();
    }

    [Fact]
    public void A_retry_moves_the_time_and_counts_only_an_attempt()
    {
        var audio = File("audio/mpeg");
        audio.SendToVimeo(Now);

        audio.RetryVimeoAt(Now.AddMinutes(1), countsAsAttempt: true);
        audio.RetryVimeoAt(Now.AddMinutes(2), countsAsAttempt: false);

        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Pending && v.Attempts == 1 && v.NextCheckAt == Now.AddMinutes(2));
    }

    [Fact]
    public void Subtitles_are_allowed_for_audio_and_video_but_not_for_an_image()
    {
        File("audio/mpeg").SetSubtitles(Polish, 10).IsSuccess.Should().BeTrue();
        File("image/png").SetSubtitles(Polish, 10).Failed().Code.Should().Be(MediaErrorCodes.SubtitlesNotAllowed);
        var video = Video().Ok();
        video.SetSubtitles(Polish, 10).IsSuccess.Should().BeTrue();
        video.SubtitlesKey(Polish).Should().Be("materials/M/film-C.pl.vtt");
    }
}
