using System.Text;
using Media.Application.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Media.Application.Tests;

public sealed class MediaUseCaseTests
{
    private readonly FakeMediaFileRepository _files = new();
    private readonly FakeMediaStorage _storage = new();
    private static readonly MediaSettings StorageAudio = new(AudioProvider.Storage, 1000);

    private readonly FakeVideoPlatform _vimeo = new();
    private readonly FakeCurrentUser _user = new();
    private readonly FakeClock _clock = new();

    private Task<Result<MediaSummary>> UploadAsync(string contentType = "image/png", string text = "obraz", string fileName = "sen.png")
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return new UploadMediaHandler(_files, _storage, StorageAudio, _user, _clock)
            .Handle(new UploadMediaCommand(new MemoryStream(bytes), contentType, fileName), CancellationToken.None);
    }

    // The request body: it can only be read forward and its length is not known up front.
    private sealed class ForwardOnlyStream(long length) : Stream
    {
        private long _left = length;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = (int)Math.Min(count, _left);
            _left -= read;
            return read;
        }
    }

    [Fact]
    public async Task An_upload_counts_its_size_while_it_streams()
    {
        var summary = (await new UploadMediaHandler(_files, _storage, StorageAudio, _user, _clock)
            .Handle(new UploadMediaCommand(new ForwardOnlyStream(3 * 1024 * 1024), "audio/mpeg", "oddech.mp3"), CancellationToken.None)).Ok();

        summary.SizeBytes.Should().Be(3 * 1024 * 1024);
        _storage.Objects[$"shared/2026/12/oddech-{summary.Code}.mp3"].Bytes.Should().HaveCount(3 * 1024 * 1024);
    }

    [Fact]
    public async Task An_image_over_its_limit_is_refused_while_it_streams_and_leaves_nothing()
    {
        var failure = (await new UploadMediaHandler(_files, _storage, StorageAudio, _user, _clock)
            .Handle(new UploadMediaCommand(new ForwardOnlyStream(20 * 1024 * 1024 + 1), "image/png", "duzy.png"), CancellationToken.None)).Failed();

        failure.Code.Should().Be(MediaErrorCodes.MediaTooLarge);
        _storage.Objects.Should().BeEmpty();
        _files.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Subtitles_over_2_MB_are_refused_while_they_stream()
    {
        var file = _files.Seed("audio/mpeg");

        var failure = (await new PutSubtitlesHandler(_files, _storage).Handle(
            new PutSubtitlesCommand(file.Code.Value, "pl", new ForwardOnlyStream(2 * 1024 * 1024 + 1), "text/vtt"), CancellationToken.None)).Failed();

        failure.Code.Should().Be(MediaErrorCodes.MediaTooLarge);
        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task An_upload_stores_the_object_under_its_key_and_saves_the_row()
    {
        var summary = (await UploadAsync()).Ok();

        summary.Kind.Should().Be("image");
        summary.ContentType.Should().Be("image/png");
        summary.SizeBytes.Should().Be(5);
        _storage.Objects.Should().ContainKey($"shared/2026/12/sen-{summary.Code}.png").WhoseValue.ContentType.Should().Be("image/png");
        _files.Saved.Should().ContainSingle(f => f.Code.Value == summary.Code && f.CreatedBy == "redaktor-1");
    }

    [Fact]
    public async Task An_upload_for_a_content_is_stored_under_its_folder()
    {
        var content = Guid.NewGuid();

        var summary = (await new UploadMediaHandler(_files, _storage, StorageAudio, _user, _clock).Handle(
            new UploadMediaCommand(new MemoryStream([1]), "image/png", "sen.png", ContentId: content), CancellationToken.None)).Ok();

        _storage.Objects.Keys.Should().Equal($"materials/{content}/sen-{summary.Code}.png");
        _files.Saved.Single().StorageKey.Should().Be($"materials/{content}/sen-{summary.Code}.png");
    }

    [Fact]
    public async Task An_upload_with_a_content_and_a_course_stores_nothing()
    {
        (await new UploadMediaHandler(_files, _storage, StorageAudio, _user, _clock).Handle(
            new UploadMediaCommand(new MemoryStream([1]), "image/png", "sen.png", Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None))
            .Failed().Kind.Should().Be(FailureKind.Validation);

        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task An_upload_with_a_refused_type_stores_nothing()
    {
        var failure = (await UploadAsync("video/mp4")).Failed();

        failure.Code.Should().Be(MediaErrorCodes.UnsupportedMediaType);
        _storage.Objects.Should().BeEmpty();
        _files.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task An_upload_without_a_user_is_unauthorized()
    {
        _user.Subject = null;

        (await UploadAsync()).Failed().Kind.Should().Be(FailureKind.Unauthorized);
        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task A_failed_save_removes_the_stored_object()
    {
        _files.FailOnSave = new InvalidOperationException("baza niedostępna");

        await FluentActions.Awaiting(() => UploadAsync()).Should().ThrowAsync<InvalidOperationException>();

        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task Getting_a_file_that_does_not_exist_is_media_not_found()
    {
        var failure = (await new GetMediaHandler(_files).Handle(new GetMediaQuery(MediaCode.New().Value), CancellationToken.None)).Failed();

        failure.Code.Should().Be(MediaErrorCodes.MediaNotFound);
        failure.Kind.Should().Be(FailureKind.NotFound);
    }

    [Fact]
    public async Task Getting_a_file_by_a_malformed_code_is_media_not_found()
    {
        (await new GetMediaHandler(_files).Handle(new GetMediaQuery("zly-kod"), CancellationToken.None)).Failed().Code
            .Should().Be(MediaErrorCodes.MediaNotFound);
    }

    [Fact]
    public async Task A_file_carries_its_texts_in_every_language()
    {
        var file = _files.Seed("audio/mpeg");
        (await new PutMediaTextsHandler(_files).Handle(new PutMediaTextsCommand(file.Code.Value, "pl", null, "podpis", "transkrypcja"), CancellationToken.None)).Ok();
        (await new PutSubtitlesHandler(_files, _storage).Handle(
            new PutSubtitlesCommand(file.Code.Value, "en", new MemoryStream("WEBVTT"u8.ToArray()), "text/vtt"), CancellationToken.None)).Ok();

        var detail = (await new GetMediaHandler(_files).Handle(new GetMediaQuery(file.Code.Value), CancellationToken.None)).Ok();

        detail.Texts.Should().BeEquivalentTo([
            new MediaTextsDto("en", null, null, null, true),
            new MediaTextsDto("pl", null, "podpis", "transkrypcja", false),
        ]);
        _storage.Objects.Should().ContainKey($"files/{file.Code.Value}.en.vtt").WhoseValue.ContentType.Should().Be("text/vtt");
    }

    [Fact]
    public async Task Subtitles_of_another_type_are_unsupported()
    {
        var file = _files.Seed("audio/mpeg");

        var failure = (await new PutSubtitlesHandler(_files, _storage).Handle(
            new PutSubtitlesCommand(file.Code.Value, "pl", new MemoryStream("x"u8.ToArray()), "text/plain"), CancellationToken.None)).Failed();

        failure.Code.Should().Be(MediaErrorCodes.UnsupportedMediaType);
        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task Deleting_texts_removes_the_subtitles_object_of_that_language()
    {
        var file = _files.Seed("audio/mpeg");
        await new PutSubtitlesHandler(_files, _storage).Handle(new PutSubtitlesCommand(file.Code.Value, "pl", new MemoryStream("WEBVTT"u8.ToArray()), "text/vtt"), CancellationToken.None);

        (await new DeleteMediaTextsHandler(_files, _storage).Handle(new DeleteMediaTextsCommand(file.Code.Value, "pl"), CancellationToken.None)).Ok();

        _storage.Objects.Should().BeEmpty();
        file.Texts.Should().BeEmpty();
    }

    [Fact]
    public async Task Deleting_subtitles_removes_their_object()
    {
        var file = _files.Seed("audio/mpeg");
        await new PutSubtitlesHandler(_files, _storage).Handle(new PutSubtitlesCommand(file.Code.Value, "pl", new MemoryStream("WEBVTT"u8.ToArray()), "text/vtt"), CancellationToken.None);

        (await new DeleteSubtitlesHandler(_files, _storage).Handle(new DeleteSubtitlesCommand(file.Code.Value, "pl"), CancellationToken.None)).Ok();

        _storage.Objects.Should().BeEmpty();
    }

    [Fact]
    public async Task A_deleted_file_waits_in_the_bin_until_it_is_restored_or_removed_for_good()
    {
        var summary = (await UploadAsync("audio/mpeg")).Ok();
        await new PutSubtitlesHandler(_files, _storage).Handle(new PutSubtitlesCommand(summary.Code, "pl", new MemoryStream("WEBVTT"u8.ToArray()), "text/vtt"), CancellationToken.None);

        var remover = new MediaFileRemover(_files, _storage, _vimeo, NullLogger<MediaFileRemover>.Instance);
        Task<Result> DeleteAsync() => new DeleteMediaHandler(_files, _user, _clock).Handle(new DeleteMediaCommand(summary.Code), CancellationToken.None);
        Task<Result<MediaDetail>> GetAsync() => new GetMediaHandler(_files).Handle(new GetMediaQuery(summary.Code), CancellationToken.None);

        (await DeleteAsync()).Ok();
        _storage.Objects.Should().HaveCount(2);
        (await GetAsync()).Failed().Code.Should().Be(MediaErrorCodes.MediaNotFound);
        _files.Saved.Single().DeletedBy.Should().Be("redaktor-1");

        (await new RestoreMediaHandler(_files).Handle(new RestoreMediaCommand(summary.Code), CancellationToken.None)).Ok();
        (await GetAsync()).Ok().Code.Should().Be(summary.Code);
        (await new PurgeMediaHandler(_files, remover).Handle(new PurgeMediaCommand(summary.Code), CancellationToken.None)).Failed().Code.Should().Be(MediaErrorCodes.MediaNotFound);

        (await DeleteAsync()).Ok();
        (await new PurgeMediaHandler(_files, remover).Handle(new PurgeMediaCommand(summary.Code), CancellationToken.None)).Ok();
        _storage.Objects.Should().BeEmpty();
        _files.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Lookup_splits_the_codes_into_found_and_missing()
    {
        var image = _files.Seed("image/png");
        var deleted = _files.Seed("application/pdf");
        deleted.Delete(FakeClock.T0);
        var unknown = MediaCode.New().Value;

        var result = (await new LookupMediaHandler(_files).Handle(
            new LookupMediaQuery([image.Code.Value, deleted.Code.Value, unknown, "zly-kod", image.Code.Value]), CancellationToken.None)).Ok();

        result.Found.Should().ContainSingle().Which.Code.Should().Be(image.Code.Value);
        result.Missing.Should().Equal(deleted.Code.Value, unknown, "zly-kod");
    }

    [Fact]
    public async Task Resolve_gives_addresses_valid_by_kind_and_purpose()
    {
        var image = _files.Seed("image/png");
        var audio = _files.Seed("audio/mpeg");
        var attachment = _files.Seed("application/pdf");
        var handler = new ResolveMediaHandler(_files, _storage, _vimeo, _clock);

        var view = (await handler.Handle(new ResolveMediaQuery([image.Code.Value, audio.Code.Value, attachment.Code.Value], "pl", "view"), CancellationToken.None)).Ok();
        var download = (await handler.Handle(new ResolveMediaQuery([image.Code.Value], "pl", "download"), CancellationToken.None)).Ok();

        view.Items.Select(i => i.ExpiresAt).Should().Equal(
            FakeClock.T0.AddMinutes(15), FakeClock.T0.AddHours(4), FakeClock.T0.AddMinutes(15));
        download.Items.Single().ExpiresAt.Should().Be(FakeClock.T0.AddHours(4));
        _storage.UrlRequests.Should().Equal(
            ($"files/{image.Code.Value}", TimeSpan.FromMinutes(15), UrlPurpose.View),
            ($"files/{audio.Code.Value}", TimeSpan.FromHours(4), UrlPurpose.View),
            ($"files/{attachment.Code.Value}", TimeSpan.FromMinutes(15), UrlPurpose.View),
            ($"files/{image.Code.Value}", TimeSpan.FromHours(4), UrlPurpose.Download));
    }

    [Fact]
    public async Task Resolve_puts_malformed_unknown_and_deleted_codes_in_missing()
    {
        var deleted = _files.Seed("image/png");
        deleted.Delete(FakeClock.T0);
        var unknown = MediaCode.New().Value;

        var result = (await new ResolveMediaHandler(_files, _storage, _vimeo, _clock).Handle(
            new ResolveMediaQuery(["zly-kod", unknown, deleted.Code.Value], "pl", "view"), CancellationToken.None)).Ok();

        result.Items.Should().BeEmpty();
        result.Missing.Should().Equal("zly-kod", unknown, deleted.Code.Value);
    }

    [Fact]
    public async Task Resolve_gives_the_texts_of_the_requested_language_or_null()
    {
        var audio = _files.Seed("audio/mpeg");
        audio.SetTexts(LanguageCode.Create("pl").Ok(), null, "podpis", "transkrypcja");
        audio.SetSubtitles(LanguageCode.Create("pl").Ok(), 10);
        var handler = new ResolveMediaHandler(_files, _storage, _vimeo, _clock);

        var polish = (await handler.Handle(new ResolveMediaQuery([audio.Code.Value], "pl", "view"), CancellationToken.None)).Ok().Items.Single();
        var english = (await handler.Handle(new ResolveMediaQuery([audio.Code.Value], "en", "view"), CancellationToken.None)).Ok().Items.Single();

        polish.Should().Match<ResolvedMedia>(i => i.Caption == "podpis" && i.Transcript == "transkrypcja" && i.Alt == null && i.SubtitlesUrl != null);
        polish.Kind.Should().Be("audio");
        english.Should().Match<ResolvedMedia>(i => i.Caption == null && i.Transcript == null && i.SubtitlesUrl == null);
    }

    [Theory]
    [InlineData("PL", "view")]
    [InlineData("pl", "stream")]
    public async Task Resolve_refuses_a_malformed_language_or_purpose(string language, string purpose)
    {
        var failure = (await new ResolveMediaHandler(_files, _storage, _vimeo, _clock).Handle(new ResolveMediaQuery([], language, purpose), CancellationToken.None)).Failed();

        failure.Kind.Should().Be(FailureKind.Validation);
    }

    [Fact]
    public async Task Resolve_refuses_more_codes_than_its_limit()
    {
        var codes = Enumerable.Range(0, MediaCodeList.MaxCount + 1).Select(_ => MediaCode.New().Value).ToList();

        (await new ResolveMediaHandler(_files, _storage, _vimeo, _clock).Handle(new ResolveMediaQuery(codes, "pl", "view"), CancellationToken.None)).Failed()
            .Kind.Should().Be(FailureKind.Validation);
    }

    [Fact]
    public async Task The_list_is_newest_first_filtered_by_kind_and_paged_by_a_cursor()
    {
        var oldest = _files.Seed("image/png", createdAt: FakeClock.T0);
        _files.Seed("audio/mpeg", createdAt: FakeClock.T0.AddMinutes(1));
        var middle = _files.Seed("image/png", createdAt: FakeClock.T0.AddMinutes(2));
        var newest = _files.Seed("image/png", createdAt: FakeClock.T0.AddMinutes(3));
        var handler = new ListMediaHandler(_files, _clock);

        var first = (await handler.Handle(new ListMediaQuery(new MediaSearch("image"), Limit: 2), CancellationToken.None)).Ok();
        var second = (await handler.Handle(new ListMediaQuery(new MediaSearch("image"), Cursor: first.NextCursor, Limit: 2), CancellationToken.None)).Ok();

        first.Items.Select(i => i.Code).Should().Equal(newest.Code.Value, middle.Code.Value);
        second.Items.Select(i => i.Code).Should().Equal(oldest.Code.Value);
        second.NextCursor.Should().BeNull();
    }

    [Theory]
    [InlineData("film", null, null)]
    [InlineData(null, "stare", null)]
    [InlineData(null, null, "losowo")]
    public async Task The_list_refuses_an_unknown_kind_view_or_order(string? kind, string? view, string? sort)
    {
        (await new ListMediaHandler(_files, _clock).Handle(new ListMediaQuery(new MediaSearch(kind), view, sort), CancellationToken.None)).Failed()
            .Kind.Should().Be(FailureKind.Validation);
    }

    [Fact]
    public async Task A_cursor_of_another_order_is_refused()
    {
        _files.Seed("image/png");
        _files.Seed("image/png");
        var handler = new ListMediaHandler(_files, _clock);
        var first = (await handler.Handle(new ListMediaQuery(new MediaSearch(), Limit: 1), CancellationToken.None)).Ok();

        (await handler.Handle(new ListMediaQuery(new MediaSearch(), Sort: "name", Cursor: first.NextCursor, Limit: 1), CancellationToken.None)).Failed()
            .Code.Should().Be("invalid_cursor");
    }

    private Task<Result<MediaSummary>> ReplaceAsync(string code, string contentType, string text = "nowy", AudioProvider audio = AudioProvider.Storage)
    {
        var remover = new MediaFileRemover(_files, _storage, _vimeo, NullLogger<MediaFileRemover>.Instance);
        return new ReplaceMediaFileHandler(_files, _storage, remover, new MediaSettings(audio, 1000), _user, _clock)
            .Handle(new ReplaceMediaFileCommand(code, new MemoryStream(Encoding.UTF8.GetBytes(text)), contentType, "sen.jpg"), CancellationToken.None);
    }

    [Fact]
    public async Task A_replaced_file_keeps_its_code_name_and_texts_and_the_old_one_can_come_back()
    {
        var code = (await UploadAsync(fileName: "Głęboki sen.png")).Ok().Code;
        var file = _files.Saved.Single();
        file.SetTexts(LanguageCode.FromStored("pl"), "Okno", null, null);
        var oldKey = file.StorageKey;

        var summary = (await ReplaceAsync(code, "image/jpeg")).Ok();

        summary.Should().Be(new MediaSummary(code, "image", "image/jpeg", 4, "ready"));
        file.OriginalFileName.Should().Be("Głęboki sen.jpg");
        file.Texts.Single().Alt.Should().Be("Okno");
        file.StorageKey.Should().StartWith("shared/2026/12/sen-").And.NotBe(oldKey);
        _storage.Objects.Keys.Should().BeEquivalentTo([file.StorageKey, oldKey]);
        var version = file.Versions.Single();
        version.Should().BeEquivalentTo(new { StorageKey = oldKey, FileName = "Głęboki sen.png", SizeBytes = 5L, ReplacedBy = "redaktor-1" });

        var remover = new MediaFileRemover(_files, _storage, _vimeo, NullLogger<MediaFileRemover>.Instance);
        var restored = (await new RestoreMediaVersionHandler(_files, remover, StorageAudio, _user, _clock)
            .Handle(new RestoreMediaVersionCommand(code, version.Id), CancellationToken.None)).Ok();

        restored.Should().Be(new MediaSummary(code, "image", "image/png", 5, "ready"));
        file.Should().BeEquivalentTo(new { StorageKey = oldKey, OriginalFileName = "Głęboki sen.png" });
        file.Versions.Single().ContentType.Value.Should().Be("image/jpeg");
        _storage.Objects.Should().HaveCount(2);
    }

    [Fact]
    public async Task Labels_are_changed_on_many_files_at_once_or_on_none()
    {
        var first = _files.Seed("image/png");
        var second = _files.Seed("application/pdf");
        first.ChangeLabels([MediaLabel.FromStored("stare")], []);
        Task<Result> ChangeAsync(string[] codes, string[] add, string[] remove)
            => new ChangeMediaLabelsHandler(_files).Handle(new ChangeMediaLabelsCommand(codes, add, remove), CancellationToken.None);

        (await ChangeAsync([first.Code.Value, second.Code.Value], [" Sen ", "kręgosłup"], ["stare"])).Ok();
        (await ChangeAsync([first.Code.Value, MediaCode.New().Value], ["inna"], [])).Failed().Code.Should().Be(MediaErrorCodes.MediaNotFound);
        (await ChangeAsync([first.Code.Value], ["a,b"], [])).Failed().Kind.Should().Be(FailureKind.Validation);

        first.Labels.Select(l => l.Name.Value).Should().BeEquivalentTo("sen", "kręgosłup");
        second.Labels.Select(l => l.Name.Value).Should().BeEquivalentTo("sen", "kręgosłup");
        (await new ListMediaLabelsHandler(_files).Handle(new ListMediaLabelsQuery(), CancellationToken.None)).Ok()
            .Should().Equal(new MediaLabelCount("kręgosłup", 2), new MediaLabelCount("sen", 2));
    }

    [Fact]
    public async Task A_file_of_another_kind_or_too_large_replaces_nothing()
    {
        var code = (await UploadAsync()).Ok().Code;
        var key = _files.Saved.Single().StorageKey;

        (await ReplaceAsync(code, "audio/mpeg")).Failed().Code.Should().Be("unsupported_media_type");
        (await ReplaceAsync(code, "image/png", new string('a', 20 * 1024 * 1024 + 1))).Failed().Code.Should().Be("media_too_large");
        (await ReplaceAsync(code, "image/png", "")).Failed().Kind.Should().Be(FailureKind.Validation);
        _files.ConflictOnSave = true;
        (await ReplaceAsync(code, "image/png")).Failed().Code.Should().Be("concurrency_conflict");

        _storage.Objects.Keys.Should().Equal(key);
    }

    [Fact]
    public async Task A_replacement_stays_when_the_old_objects_cannot_be_removed()
    {
        var file = _files.Seed("audio/mpeg");
        var old = await _vimeo.CreateAsync(file.Code, "stary", 1, CancellationToken.None);
        file.SendToVimeo(_clock.GetUtcNow());
        file.VimeoUploadStarted(old.VideoId);
        file.VimeoReady();
        _storage.DeleteFails = new IOException("magazyn nie odpowiada");

        (await ReplaceAsync(file.Code.Value, "audio/mpeg", audio: AudioProvider.Vimeo)).Ok();

        _storage.Objects.Should().ContainKey(file.StorageKey, "wiersz już na niego wskazuje");
        _files.Saves.Should().Be(1);
    }

    [Fact]
    public async Task A_replaced_picture_loses_its_point_and_a_restored_recording_plays_as_long_as_before()
    {
        var picture = _files.Seed("image/png");
        picture.SetFocalPoint(FocalPoint.Create(0.2, 0.8).Ok()).IsSuccess.Should().BeTrue();
        (await ReplaceAsync(picture.Code.Value, "image/png")).Ok();
        picture.FocalX.Should().BeNull();

        var recording = _files.Seed("audio/mpeg");
        recording.Replace(recording.StorageKey + "-1", recording.ContentType, 10, "redaktor-1", _clock.GetUtcNow(), 90).IsSuccess.Should().BeTrue();
        recording.Replace(recording.StorageKey + "-2", recording.ContentType, 10, "redaktor-1", _clock.GetUtcNow(), 30).IsSuccess.Should().BeTrue();
        recording.RestoreVersion(recording.Versions.Single(v => v.DurationSeconds == 90).Id, "redaktor-1", _clock.GetUtcNow()).IsSuccess.Should().BeTrue();
        recording.DurationSeconds.Should().Be(90);
    }

    [Fact]
    public async Task A_replaced_recording_goes_to_vimeo_again_and_its_old_video_is_deleted()
    {
        var file = _files.Seed("audio/mpeg");
        var old = await _vimeo.CreateAsync(file.Code, "stary", 1, CancellationToken.None);
        file.SendToVimeo(_clock.GetUtcNow());
        file.VimeoUploadStarted(old.VideoId);
        file.VimeoReady();

        (await ReplaceAsync(file.Code.Value, "audio/mpeg", audio: AudioProvider.Vimeo)).Ok().Status.Should().Be("pending");

        file.Vimeo!.VideoId.Should().BeNull();
        _vimeo.Videos.Should().BeEmpty();
    }
}
