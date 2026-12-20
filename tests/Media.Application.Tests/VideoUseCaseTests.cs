using Media.Application.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Media.Application.Tests;

public sealed class VideoUseCaseTests
{
    private const long MaxBytes = 1000;
    private static readonly LanguageCode Polish = LanguageCode.Create("pl").Ok();

    private readonly FakeMediaFileRepository _files = new();
    private readonly FakeMediaStorage _storage = new();
    private readonly FakeVideoPlatform _vimeo = new();
    private readonly FakeCurrentUser _user = new();
    private readonly FakeClock _clock = new();

    private Task<Result<RegisteredVideo>> RegisterAsync(string type = "video/mp4", long size = 500, string? name = "Film o śnie.mp4", Guid? contentId = null)
        => new RegisterVideoHandler(_files, _vimeo, new MediaSettings(AudioProvider.Storage, MaxBytes), _user, _clock)
            .Handle(new RegisterVideoCommand(name, type, size, contentId, null), CancellationToken.None);

    private async Task<ResolveResult> ResolveAsync(string purpose, params MediaFile[] files)
        => (await new ResolveMediaHandler(_files, _storage, _vimeo, _clock)
            .Handle(new ResolveMediaQuery(files.Select(f => f.Code.Value).ToList(), "pl", purpose), CancellationToken.None)).Ok();

    private async Task<MediaFile> ReadyVideoAsync()
    {
        var registered = (await RegisterAsync()).Ok();
        var file = _files.Saved.Single(f => f.Code.Value == registered.Code);
        file.VimeoReady();
        return file;
    }

    private MediaFile ReadyAudio()
    {
        var audio = _files.Seed("audio/mpeg");
        audio.SendToVimeo(FakeClock.T0);
        audio.VimeoUploadStarted("audio-1");
        audio.VimeoReady();
        return audio;
    }

    [Fact]
    public async Task A_registered_video_gets_an_upload_address_and_waits_for_the_file()
    {
        var content = Guid.NewGuid();

        var registered = (await RegisterAsync(contentId: content)).Ok();

        registered.UploadUrl.Should().Be(new Uri("https://tus.test/v1"));
        var file = _files.Saved.Single();
        _vimeo.Created.Should().Equal((file.Code, "Film o śnie.mp4", 500));
        file.Code.Value.Should().Be(registered.Code);
        file.StorageKey.Should().Be($"materials/{content}/film-o-snie-{registered.Code}.mp4");
        file.CreatedBy.Should().Be("redaktor-1");
        MediaSummary.Of(file).Should().Be(new MediaSummary(registered.Code, "video", "video/mp4", 500, "uploading"));
        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task A_video_without_vimeo_is_refused_as_video_not_supported()
    {
        _vimeo.Enabled = false;

        var failure = (await RegisterAsync()).Failed();

        failure.Code.Should().Be(MediaErrorCodes.VideoNotSupported);
        failure.Kind.Should().Be(FailureKind.Validation);
        _files.Saved.Should().BeEmpty();
    }

    [Theory]
    [InlineData("video/mp4", MaxBytes + 1, "film.mp4", MediaErrorCodes.MediaTooLarge)]
    [InlineData("audio/mpeg", 10, "film.mp3", MediaErrorCodes.UnsupportedMediaType)]
    [InlineData("video/x-msvideo", 10, "film.avi", MediaErrorCodes.UnsupportedMediaType)]
    [InlineData("video/mp4", 0, "film.mp4", Failure.ValidationFailedCode)]
    [InlineData("video/mp4", 10, null, Failure.ValidationFailedCode)]
    public async Task A_video_over_the_limit_or_invalid_creates_nothing_in_vimeo(string type, long size, string? name, string code)
    {
        (await RegisterAsync(type, size, name)).Failed().Code.Should().Be(code);

        _vimeo.Created.Should().BeEmpty();
        _files.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Without_a_user_nothing_is_created()
    {
        _user.Subject = null;

        (await RegisterAsync()).Failed().Kind.Should().Be(FailureKind.Unauthorized);

        _vimeo.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task A_busy_platform_is_unavailable_and_not_an_error_of_the_editor()
    {
        _vimeo.Fails = new VideoPlatformBusyException(FakeClock.T0.AddMinutes(1));

        (await RegisterAsync()).Failed().Kind.Should().Be(FailureKind.Unavailable);

        _files.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task A_row_that_is_not_saved_removes_the_video()
    {
        _files.FailOnSave = new InvalidOperationException("baza niedostępna");

        await FluentActions.Awaiting(() => RegisterAsync()).Should().ThrowAsync<InvalidOperationException>();

        _vimeo.Created.Should().HaveCount(1);
        _vimeo.Videos.Should().BeEmpty();
    }

    [Fact]
    public async Task Resolve_gives_a_ready_video_as_hls_with_the_expiry_of_the_platform()
    {
        var video = await ReadyVideoAsync();
        video.SetTexts(Polish, null, "podpis", null);
        video.SetSubtitles(Polish, 10);

        var item = (await ResolveAsync("view", video)).Items.Single();

        item.Should().Match<ResolvedMedia>(i => i.Kind == "video" && i.ContentType == "application/vnd.apple.mpegurl" && i.SizeBytes == null
            && i.Url == new Uri("https://vimeo.test/v1.m3u8") && i.ExpiresAt == FakeVideoPlatform.LinkExpiry && i.Caption == "podpis");
        item.SubtitlesUrl!.Host.Should().Be("storage.test");
        _storage.UrlRequests.Should().Equal((video.SubtitlesKey(Polish)!, TimeSpan.FromHours(4), UrlPurpose.View));
    }

    [Fact]
    public async Task Resolve_for_download_gives_a_file_link()
    {
        var video = await ReadyVideoAsync();
        var audio = ReadyAudio();

        var items = (await ResolveAsync("download", video, audio)).Items;

        items.Select(i => (i.Url.ToString(), i.ContentType, i.SizeBytes)).Should().Equal(
            ("https://vimeo.test/v1-File.mp4", "video/mp4", 77L), ("https://vimeo.test/audio-1-SmallestFile.mp4", "video/mp4", 77L));
        items.Select(i => i.Kind).Should().Equal("video", "audio");
    }

    [Fact]
    public async Task Resolve_puts_a_video_that_is_not_ready_or_has_no_link_in_missing()
    {
        (await RegisterAsync()).Ok();
        var uploading = _files.Saved.Single();
        var image = _files.Seed("image/png");
        var ready = ReadyAudio();

        var result = await ResolveAsync("view", uploading, image, ready);
        result.Items.Select(i => i.Code).Should().Equal(image.Code.Value, ready.Code.Value);
        result.Missing.Should().Equal(uploading.Code.Value);
        _vimeo.LinkRequests.Should().Equal(("audio-1", VideoLinkKind.Stream));

        _vimeo.GivesLinks = false;
        var withoutLinks = await ResolveAsync("view", uploading, image, ready);
        withoutLinks.Items.Select(i => i.Code).Should().Equal(image.Code.Value);
        withoutLinks.Missing.Should().Equal(uploading.Code.Value, ready.Code.Value);
    }

    [Fact]
    public async Task Deleting_a_video_removes_it_from_vimeo()
    {
        var video = await ReadyVideoAsync();
        video.SetSubtitles(Polish, 10);
        await _storage.UploadAsync(video.SubtitlesKey(Polish)!, new MemoryStream([1]), "text/vtt", CancellationToken.None);

        (await DeleteAsync(video)).Ok();

        _vimeo.Videos.Should().BeEmpty();
        _storage.Objects.Should().BeEmpty();
        video.DeletedAt.Should().Be(FakeClock.T0);
    }

    [Fact]
    public async Task Deleting_audio_on_its_way_to_vimeo_removes_the_original_and_the_converted_object()
    {
        var audio = _files.Seed("audio/mpeg");
        audio.SendToVimeo(FakeClock.T0);
        foreach (var key in new[] { audio.StorageKey, MediaKey.Converted(audio.StorageKey) })
            await _storage.UploadAsync(key, new MemoryStream([1]), "audio/mpeg", CancellationToken.None);

        (await DeleteAsync(audio)).Ok();

        _storage.Objects.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // e.g. a revoked token
    public async Task A_file_is_deleted_also_when_vimeo_does_not_answer_or_refuses(bool refuses)
    {
        var video = await ReadyVideoAsync();
        _vimeo.Fails = refuses ? new HttpRequestException("401") : new VideoPlatformBusyException(FakeClock.T0.AddMinutes(1));

        (await DeleteAsync(video)).Ok();

        video.DeletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Lookup_the_list_and_the_details_give_the_status()
    {
        (await RegisterAsync()).Ok();
        var video = _files.Saved.Single();
        var image = _files.Seed("image/png", createdAt: FakeClock.T0.AddMinutes(-1));

        var lookup = (await new LookupMediaHandler(_files).Handle(new LookupMediaQuery([video.Code.Value, image.Code.Value]), CancellationToken.None)).Ok();
        var list = (await new ListMediaHandler(_files, _clock).Handle(new ListMediaQuery(new MediaSearch()), CancellationToken.None)).Ok();
        var detail = (await new GetMediaHandler(_files).Handle(new GetMediaQuery(video.Code.Value), CancellationToken.None)).Ok();

        lookup.Found.ToDictionary(f => f.Code, f => f.Status).Should().BeEquivalentTo(
            new Dictionary<string, string> { [video.Code.Value] = "uploading", [image.Code.Value] = "ready" });
        list.Items.Select(i => i.Status).Should().Equal("uploading", "ready");
        detail.Status.Should().Be("uploading");
    }

    // Into the bin and out of it for good.
    private async Task<Result> DeleteAsync(MediaFile file)
    {
        (await new DeleteMediaHandler(_files, new FakeCurrentUser(), _clock).Handle(new DeleteMediaCommand(file.Code.Value), CancellationToken.None)).Ok();
        return await new PurgeMediaHandler(_files, new MediaFileRemover(_files, _storage, _vimeo, NullLogger<MediaFileRemover>.Instance))
            .Handle(new PurgeMediaCommand(file.Code.Value), CancellationToken.None);
    }
}
