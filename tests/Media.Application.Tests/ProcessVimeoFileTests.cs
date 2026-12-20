using Media.Application.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Media.Application.Tests;

public sealed class ProcessVimeoFileTests
{
    private static readonly DateTimeOffset T0 = FakeClock.T0;
    private static readonly WorkerSettings Settings = new(
        StatusCheckInterval: TimeSpan.FromSeconds(30), RetryDelay: TimeSpan.FromMinutes(1), MaxAttempts: 5,
        ConversionTimeout: TimeSpan.FromMinutes(30), AbandonedUploadAfter: TimeSpan.FromDays(1));

    private readonly FakeMediaFileRepository _files = new();
    private readonly FakeMediaStorage _storage = new();
    private readonly FakeVideoPlatform _vimeo = new();
    private readonly FakeAudioConverter _ffmpeg = new();
    private readonly FakeClock _clock = new();

    private async Task<MediaFile> UploadAsync(string type = "audio/mpeg", AudioProvider provider = AudioProvider.Vimeo)
    {
        var summary = (await new UploadMediaHandler(_files, _storage, new MediaSettings(provider, 1000), new FakeCurrentUser(), _clock)
            .Handle(new UploadMediaCommand(new MemoryStream([1, 2]), type, "Relaksacja.mp3"), CancellationToken.None)).Ok();
        return _files.Saved.Single(f => f.Code.Value == summary.Code);
    }

    private Task<bool> ProcessAsync()
        => new ProcessVimeoFileHandler(_files, _storage, _vimeo, _ffmpeg,
                new MediaFileRemover(_files, _storage, _vimeo, NullLogger<MediaFileRemover>.Instance), Settings, _clock, NullLogger<ProcessVimeoFileHandler>.Instance)
            .Handle(new ProcessVimeoFileCommand(), CancellationToken.None);

    private async Task<MediaFile> ProcessingAudioAsync()
    {
        var audio = await UploadAsync();
        (await ProcessAsync()).Should().BeTrue();
        _clock.Now = audio.Vimeo!.NextCheckAt!.Value;
        return audio;
    }

    [Fact]
    public async Task Audio_uploaded_in_the_vimeo_mode_waits_for_conversion_and_is_not_ready()
    {
        var audio = await UploadAsync();
        var image = await UploadAsync("image/png");

        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Pending && v.NextCheckAt == T0 && v.VideoId == null);
        MediaSummary.Of(audio).Status.Should().Be("pending");
        _storage.Objects.Should().ContainKey(audio.StorageKey);
        image.Vimeo.Should().BeNull();
    }

    [Fact]
    public async Task Audio_in_the_storage_mode_never_touches_vimeo()
    {
        var audio = await UploadAsync(provider: AudioProvider.Storage);

        audio.Vimeo.Should().BeNull();
        MediaSummary.Of(audio).Status.Should().Be("ready");
        (await ProcessAsync()).Should().BeFalse();
        _vimeo.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task Pending_audio_is_converted_sent_and_becomes_processing()
    {
        var audio = await UploadAsync();

        (await ProcessAsync()).Should().BeTrue();

        _ffmpeg.Inputs.Should().Equal($"input:{audio.StorageKey}");
        _vimeo.Created.Should().Equal((audio.Code, "Relaksacja.mp3", FakeAudioConverter.Mp4.Length));
        _vimeo.Videos["v1"].Should().Equal(FakeAudioConverter.Mp4);
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v1" && v.State == VimeoState.Processing && v.NextCheckAt == T0.AddSeconds(30));
        _storage.Objects.Keys.Should().Equal(audio.StorageKey);
        (await ProcessAsync()).Should().BeFalse(); // nothing is due yet
    }

    [Fact]
    public async Task A_video_that_is_still_processing_is_checked_again_later()
    {
        var audio = await ProcessingAudioAsync();

        await ProcessAsync();

        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Processing && v.NextCheckAt == T0.AddSeconds(60));
        _storage.Objects.Should().ContainKey(audio.StorageKey);
    }

    [Fact]
    public async Task When_vimeo_is_ready_the_file_is_ready_and_its_original_stays_for_its_versions()
    {
        var audio = await ProcessingAudioAsync();
        _vimeo.Status = VideoStatus.Ready;

        await ProcessAsync();

        audio.IsReady.Should().BeTrue();
        _storage.Objects.Keys.Should().Equal([audio.StorageKey], "z tego obiektu wcześniejsza wersja trafia do Vimeo ponownie");
        _vimeo.Videos.Should().ContainKey("v1");
    }

    [Theory]
    [InlineData(VideoStatus.Failed)]
    [InlineData(VideoStatus.Missing)]
    public async Task A_video_vimeo_could_not_process_fails_and_keeps_the_original(VideoStatus status)
    {
        var audio = await ProcessingAudioAsync();
        _vimeo.Status = status;

        await ProcessAsync();

        audio.Vimeo!.State.Should().Be(VimeoState.Failed);
        _storage.Objects.Should().ContainKey(audio.StorageKey);
    }

    [Fact]
    public async Task A_failed_conversion_is_retried_later_and_later_and_then_fails()
    {
        var audio = await UploadAsync();
        _ffmpeg.Fails = new AudioConversionException("uszkodzony plik");

        foreach (var minutes in new[] { 1, 2, 4, 8 })
        {
            (await ProcessAsync()).Should().BeTrue();
            audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Pending && v.NextCheckAt == _clock.Now.AddMinutes(minutes));
            _clock.Now = audio.Vimeo!.NextCheckAt!.Value;
        }

        (await ProcessAsync()).Should().BeTrue();

        audio.Vimeo!.State.Should().Be(VimeoState.Failed);
        _storage.Objects.Keys.Should().Equal(audio.StorageKey);
        _vimeo.Videos.Should().BeEmpty();
        _clock.Now = _clock.Now.AddYears(1);
        (await ProcessAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task A_repeated_attempt_removes_the_video_of_the_previous_one()
    {
        var audio = await UploadAsync();
        _vimeo.BeforeUpload = () => throw new IOException("zerwane połączenie");
        await ProcessAsync();
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v1" && v.State == VimeoState.Pending && v.Attempts == 1);

        _vimeo.BeforeUpload = null;
        _clock.Now = audio.Vimeo!.NextCheckAt!.Value;
        await ProcessAsync();

        _vimeo.Videos.Keys.Should().Equal("v2");
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.VideoId == "v2" && v.State == VimeoState.Processing);
    }

    [Fact]
    public async Task A_converted_object_that_cannot_be_removed_repeats_the_attempt()
    {
        var audio = await UploadAsync();
        _storage.DeleteFails = new IOException("magazyn");
        await ProcessAsync();
        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Pending && v.Attempts == 1);

        _storage.DeleteFails = null;
        _clock.Now = audio.Vimeo!.NextCheckAt!.Value;
        await ProcessAsync();

        audio.Vimeo!.State.Should().Be(VimeoState.Processing);
        _storage.Objects.Keys.Should().Equal(audio.StorageKey);
        _vimeo.Videos.Keys.Should().Equal("v2");
    }

    [Fact]
    public async Task A_file_that_fails_for_good_while_sending_leaves_no_video()
    {
        var audio = await UploadAsync();
        _vimeo.BeforeUpload = () => throw new IOException("zerwane połączenie");

        for (var attempt = 0; attempt < Settings.MaxAttempts; attempt++)
        {
            await ProcessAsync();
            _clock.Now = audio.Vimeo!.NextCheckAt ?? _clock.Now;
        }

        audio.Vimeo!.State.Should().Be(VimeoState.Failed);
        _vimeo.Videos.Should().BeEmpty();
        _storage.Objects.Keys.Should().Equal(audio.StorageKey);
    }

    [Theory]
    [InlineData(true)] // before the video is created
    [InlineData(false)] // while it is being sent
    public async Task A_file_deleted_during_the_conversion_leaves_no_video_and_no_converted_object(bool early)
    {
        var audio = await UploadAsync();
        void DeletedByTheEditor()
        {
            _storage.Objects.Clear();
            _files.ConflictOnSave = true;
        }

        if (early) _ffmpeg.Before = DeletedByTheEditor;
        else _vimeo.BeforeUpload = () => { DeletedByTheEditor(); return Task.CompletedTask; };

        (await ProcessAsync()).Should().BeTrue();

        _vimeo.Created.Should().HaveCount(1);
        _vimeo.Videos.Should().BeEmpty();
        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task A_file_changed_by_an_editor_during_the_conversion_keeps_its_video()
    {
        var audio = await UploadAsync();
        _ffmpeg.Before = () =>
        {
            _files.ConflictOnSave = true; // a new name, the rights, the bin
            _files.StillThere = true;
        };

        (await ProcessAsync()).Should().BeTrue();

        audio.Vimeo!.State.Should().Be(VimeoState.Processing);
        _vimeo.Videos.Should().ContainKey(audio.Vimeo.VideoId!);
        _vimeo.Created.Should().HaveCount(1);
    }

    [Fact]
    public async Task A_busy_platform_waits_until_its_reset_without_losing_an_attempt()
    {
        var audio = await UploadAsync();
        _vimeo.Fails = new VideoPlatformBusyException(T0.AddMinutes(3));

        await ProcessAsync();

        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Pending && v.Attempts == 0 && v.NextCheckAt == T0.AddMinutes(3));
    }

    [Fact]
    public async Task An_unreachable_platform_never_fails_a_file_that_is_processing()
    {
        var audio = await ProcessingAudioAsync();

        for (var i = 0; i < 10; i++)
        {
            _vimeo.Fails = i % 2 == 0 ? new HttpRequestException("odmowa") : new VideoPlatformBusyException(_clock.Now.AddMinutes(1));
            (await ProcessAsync()).Should().BeTrue();
            _clock.Now = audio.Vimeo!.NextCheckAt!.Value;
        }

        audio.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Processing && v.Attempts == 0);
    }

    [Fact]
    public async Task A_video_goes_from_uploading_through_processing_to_ready()
    {
        var video = await RegisterVideoAsync();
        _vimeo.Status = VideoStatus.Uploading;
        await ProcessAsync();
        video.Vimeo.Should().Match<VimeoAsset>(v => v.State == VimeoState.Uploading && v.NextCheckAt == T0.AddSeconds(30));

        _clock.Now = T0.AddSeconds(30);
        _vimeo.Status = VideoStatus.Processing;
        await ProcessAsync();
        video.Vimeo!.State.Should().Be(VimeoState.Processing);

        _clock.Now = T0.AddSeconds(60);
        _vimeo.Status = VideoStatus.Ready;
        await ProcessAsync();
        video.IsReady.Should().BeTrue();
        _ffmpeg.Inputs.Should().BeEmpty();
    }

    [Fact]
    public async Task An_abandoned_video_upload_is_removed_after_the_configured_time()
    {
        var video = await RegisterVideoAsync();
        _vimeo.Status = VideoStatus.Uploading;
        _clock.Now = T0 + Settings.AbandonedUploadAfter - TimeSpan.FromSeconds(1);
        await ProcessAsync();
        _files.Saved.Should().Contain(video);

        _clock.Now = video.Vimeo!.NextCheckAt!.Value;
        await ProcessAsync();

        _files.Saved.Should().BeEmpty();
        _vimeo.Videos.Should().BeEmpty();
    }

    [Fact]
    public async Task After_the_mode_changes_to_storage_the_vimeo_files_still_resolve_from_vimeo()
    {
        var old = await ProcessingAudioAsync();
        _vimeo.Status = VideoStatus.Ready;
        await ProcessAsync();

        var fresh = await UploadAsync(provider: AudioProvider.Storage);

        var items = (await new ResolveMediaHandler(_files, _storage, _vimeo, _clock)
            .Handle(new ResolveMediaQuery([old.Code.Value, fresh.Code.Value], "pl", "view"), CancellationToken.None)).Ok().Items;
        items.Select(i => i.Url.Host).Should().Equal("vimeo.test", "storage.test");
    }

    private async Task<MediaFile> RegisterVideoAsync()
    {
        (await new RegisterVideoHandler(_files, _vimeo, new MediaSettings(AudioProvider.Storage, 1000), new FakeCurrentUser(), _clock)
            .Handle(new RegisterVideoCommand("film.mp4", "video/mp4", 500, null, null), CancellationToken.None)).Ok();
        return _files.Saved.Single();
    }
}
