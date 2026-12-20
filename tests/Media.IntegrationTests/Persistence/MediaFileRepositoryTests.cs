using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using Media.Infrastructure.Persistence;
using Media.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Media.IntegrationTests.Persistence;

public sealed class MediaFileRepositoryTests(SqlServerFixture sql) : IClassFixture<SqlServerFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly LanguageCode Polish = LanguageCode.FromStored("pl");

    private async Task<MediaFile> SaveAsync(string contentType, DateTimeOffset createdAt, Action<MediaFile>? describe = null, string name = "plik.bin", long size = 100)
    {
        var code = MediaCode.New();
        var upload = MediaFile.Upload(code, $"shared/2026/12/plik-{code}.bin", MediaContentType.Create(contentType).TryGetValue(out var t, out _) ? t : default,
            size, name, "redaktor-1", createdAt);
        upload.TryGetValue(out var file, out _).Should().BeTrue();
        describe?.Invoke(file!);
        await using var db = sql.CreateDb();
        var files = new MediaFileRepository(db);
        files.Add(file!);
        (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        return file!;
    }

    [Fact]
    public async Task A_saved_file_is_read_back_with_its_texts()
    {
        var now = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        var saved = await SaveAsync("audio/mpeg", now, f =>
        {
            f.SetTexts(Polish, null, "podpis", "transkrypcja");
            f.SetSubtitles(Polish, 10);
        });

        await using var db = sql.CreateDb();
        var file = await new MediaFileRepository(db).FindAsync(saved.Code, Ct);

        file.Should().NotBeNull();
        file!.Kind.Should().Be(MediaKind.Audio);
        file.ContentType.Value.Should().Be("audio/mpeg");
        file.CreatedAt.Should().Be(now);
        file.Texts.Should().ContainSingle().Which.Should().Match<MediaFileText>(t =>
            t.Language == Polish && t.Caption == "podpis" && t.Transcript == "transkrypcja"
            && t.SubtitlesStorageKey == $"shared/2026/12/plik-{saved.Code}.pl.vtt");
    }

    // A file stored before the folders keeps the old keys of its row; new subtitles replace the old object.
    [Fact]
    public async Task Subtitles_of_a_file_stored_before_the_folders_keep_their_key()
    {
        var saved = await SaveAsync("audio/mpeg", DateTimeOffset.UtcNow, f => f.SetSubtitles(Polish, 10));
        var old = $"subtitles/{saved.Code}/pl.vtt";
        await using (var db = sql.CreateDb())
            await db.Database.ExecuteSqlAsync($"UPDATE media.mtext_media_file_text SET mtext_subtitles_storage_key = {old} WHERE mfile_id = {saved.Id}", Ct);

        await using var read = sql.CreateDb();
        var file = await new MediaFileRepository(read).FindAsync(saved.Code, Ct);
        file!.SetSubtitles(Polish, 20).IsSuccess.Should().BeTrue();

        file.Texts.Single().SubtitlesStorageKey.Should().Be(old);
    }

    [Fact]
    public async Task The_state_in_vimeo_is_read_back_and_a_file_of_the_storage_has_none()
    {
        var now = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
        var pending = await SaveAsync("audio/mpeg", now, f => f.SendToVimeo(now));
        var processing = await SaveAsync("audio/mpeg", now, f =>
        {
            f.SendToVimeo(now);
            f.VimeoUploadStarted("123");
            f.RetryVimeoAt(now, countsAsAttempt: true);
            f.VimeoProcessing(now.AddMinutes(1));
        });
        var stored = await SaveAsync("audio/mpeg", now);

        await using var db = sql.CreateDb();
        var files = new MediaFileRepository(db);

        (await files.FindAsync(pending.Code, Ct))!.Vimeo.Should().BeEquivalentTo(
            new { VideoId = (string?)null, State = VimeoState.Pending, Attempts = 0, NextCheckAt = (DateTimeOffset?)now });
        (await files.FindAsync(processing.Code, Ct))!.Vimeo.Should().BeEquivalentTo(
            new { VideoId = "123", State = VimeoState.Processing, Attempts = 1, NextCheckAt = (DateTimeOffset?)now.AddMinutes(1) });
        (await files.FindAsync(stored.Code, Ct))!.Vimeo.Should().BeNull();
    }

    [Fact]
    public async Task A_video_is_saved_and_listed_by_its_kind()
    {
        var code = MediaCode.New();
        MediaFile.RegisterVideo(code, $"shared/2026/12/film-{code}.mp4", MediaContentType.FromStored("video/mp4"), 6_000_000_000, long.MaxValue,
            "film.mp4", "redaktor-1", "456", DateTimeOffset.UtcNow).TryGetValue(out var video, out _).Should().BeTrue();
        await using (var db = sql.CreateDb())
        {
            var files = new MediaFileRepository(db);
            files.Add(video!);
            (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        }

        await using var read = sql.CreateDb();
        (await new MediaFileRepository(read).ListAsync(Of(MediaKind.Video), MediaView.All, MediaSort.Newest, null, 10, Ct)).Should().ContainSingle().Which
            .Should().Match<MediaFile>(f => f.Code == code && f.SizeBytes == 6_000_000_000 && f.Vimeo!.State == VimeoState.Uploading);
    }

    [Fact]
    public async Task Changed_texts_are_saved()
    {
        var saved = await SaveAsync("image/png", DateTimeOffset.UtcNow, f => f.SetTexts(Polish, "stary", null, null));

        await using (var db = sql.CreateDb())
        {
            var files = new MediaFileRepository(db);
            var file = await files.FindAsync(saved.Code, Ct);
            file!.SetTexts(Polish, "nowy", "podpis", null);
            file.SetTexts(LanguageCode.FromStored("en"), "new", null, null);
            (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        }

        await using var read = sql.CreateDb();
        (await new MediaFileRepository(read).FindAsync(saved.Code, Ct))!.Texts.Select(t => (t.Language.Value, t.Alt))
            .Should().BeEquivalentTo([("pl", "nowy"), ("en", "new")]);
    }

    [Fact]
    public async Task A_deleted_file_is_invisible()
    {
        var saved = await SaveAsync("image/png", DateTimeOffset.UtcNow, f => f.SetTexts(Polish, "alt", null, null));
        await using (var db = sql.CreateDb())
        {
            var files = new MediaFileRepository(db);
            (await files.FindAsync(saved.Code, Ct))!.Delete(DateTimeOffset.UtcNow);
            (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        }

        await using var read = sql.CreateDb();
        var repository = new MediaFileRepository(read);
        (await repository.FindAsync(saved.Code, Ct)).Should().BeNull();
        (await repository.FindManyAsync([saved.Code], Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task The_list_is_newest_first_by_kind_and_continues_after_a_key()
    {
        var at = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var older = await SaveAsync("application/pdf", at);
        var newer = await SaveAsync("application/pdf", at.AddMinutes(1));
        await SaveAsync("image/png", at.AddMinutes(2), f => f.SetTexts(Polish, "alt", null, null));

        await using var db = sql.CreateDb();
        var repository = new MediaFileRepository(db);
        var first = await repository.ListAsync(Of(MediaKind.Attachment), MediaView.All, MediaSort.Newest, null, 1, Ct);
        var next = await repository.ListAsync(Of(MediaKind.Attachment), MediaView.All, MediaSort.Newest, MediaPageKey.Of(first[0], MediaSort.Newest), 1, Ct);

        first.Single().Id.Should().Be(newer.Id);
        next.Single().Id.Should().Be(older.Id);
    }

    private static readonly DateOnly Today = new(2026, 12, 20);

    private static MediaFilter Of(MediaKind? kind, params string[] words) => new(kind, words, null, Polish, null, [], null, Today);

    [Theory]
    [InlineData(MediaSort.Newest, "łóżko", "zegar", "lampa", "Lampa", "biurko")]
    [InlineData(MediaSort.Oldest, "biurko", "Lampa", "lampa", "zegar", "łóżko")]
    [InlineData(MediaSort.Name, "biurko", "Lampa", "lampa", "łóżko", "zegar")]
    [InlineData(MediaSort.Largest, "łóżko", "zegar", "lampa", "Lampa", "biurko")]
    public async Task Every_order_goes_through_the_pages_without_a_gap(MediaSort sort, params string[] expected)
    {
        var at = new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var among = new List<Guid>();
        foreach (var (name, minute) in new[] { ("biurko", 0), ("Lampa", 1), ("lampa", 2), ("zegar", 3), ("łóżko", 4) })
            among.Add((await SaveAsync("image/png", at.AddMinutes(minute), name: name, size: 100 + minute)).Id);
        await using var db = sql.CreateDb();
        var repository = new MediaFileRepository(db);

        var names = new List<string>();
        MediaPageKey? after = null;
        while ((await repository.ListAsync(Of(null) with { Among = among }, MediaView.All, sort, after, 1, Ct)).SingleOrDefault() is { } file)
        {
            names.Add(file.OriginalFileName);
            after = MediaPageKey.Of(file, sort);
        }

        // Names that differ only in the size of letters are equal to the sort; the id decides between them, so either may come first.
        names.Should().Equal(expected, (name, wanted) => string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase));
        names.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Every_word_is_looked_for_in_the_name_and_in_the_texts_also_without_polish_letters()
    {
        var now = DateTimeOffset.UtcNow;
        var lamp = await SaveAsync("image/png", now, f => f.SetTexts(Polish, "Łóżko przy oknie", "Wieczór", null), "qz7-lampa.png");
        await SaveAsync("image/png", now, name: "qz7-kubek.png");
        await using var db = sql.CreateDb();
        var repository = new MediaFileRepository(db);

        (await repository.ListAsync(Of(null, "LOZKO", "qz7", "wieczor"), MediaView.All, MediaSort.Newest, null, 10, Ct)).Select(f => f.Id).Should().Equal(lamp.Id);
        (await repository.ListAsync(Of(null, "qz7", "biurko"), MediaView.All, MediaSort.Newest, null, 10, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task The_views_and_their_counts_tell_what_waits_for_someone()
    {
        var now = DateTimeOffset.UtcNow;
        var described = await SaveAsync("image/png", now, f => f.SetTexts(Polish, "Okno", null, null));
        var bare = await SaveAsync("image/png", now.AddSeconds(1), f => f.SetTexts(LanguageCode.FromStored("en"), "Window", null, null));
        var processing = await SaveAsync("audio/mpeg", now.AddSeconds(2), f => f.SendToVimeo(now));
        var ready = await SaveAsync("audio/mpeg", now.AddSeconds(3), f =>
        {
            f.SendToVimeo(now);
            f.VimeoReady();
        });
        var filter = Of(null) with { Among = [described.Id, bare.Id, processing.Id, ready.Id], Used = [described.Id, processing.Id] };
        await using var db = sql.CreateDb();
        var repository = new MediaFileRepository(db);
        async Task<IEnumerable<Guid>> In(MediaView view) => (await repository.ListAsync(filter, view, MediaSort.Newest, null, 10, Ct)).Select(f => f.Id);

        (await In(MediaView.Undescribed)).Should().Equal(bare.Id);
        (await In(MediaView.Unused)).Should().Equal(ready.Id, bare.Id);
        (await In(MediaView.Preparing)).Should().Equal(processing.Id);
        (await repository.CountAsync(filter, Ct)).Should().Be(new MediaCounts(4, 1, 2, 1, 0, 0));
    }

    [Fact]
    public async Task Any_number_of_used_files_can_be_given()
    {
        var file = await SaveAsync("image/png", DateTimeOffset.UtcNow, size: 987_654_321 % 20_000_000);
        await using var db = sql.CreateDb();
        var used = Enumerable.Range(0, 5000).Select(_ => Guid.CreateVersion7()).ToList();

        var found = await new MediaFileRepository(db).ListAsync(
            Of(null) with { SizeBytes = file.SizeBytes, Used = used }, MediaView.Unused, MediaSort.Newest, null, 10, Ct);

        found.Select(f => f.Id).Should().Equal(file.Id);
    }

    [Fact]
    public async Task A_replaced_recording_is_saved_with_a_new_state_in_vimeo()
    {
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var saved = await SaveAsync("audio/mpeg", now, f =>
        {
            f.SendToVimeo(now);
            f.VimeoUploadStarted("123");
            f.VimeoReady();
        });
        await using (var db = sql.CreateDb())
        {
            var files = new MediaFileRepository(db);
            var file = (await files.FindAsync(saved.Code, Ct))!;
            file.Replace("shared/nowy.ogg", MediaContentType.FromStored("audio/ogg"), 7, "redaktor-2", now).IsSuccess.Should().BeTrue();
            file.SendToVimeo(now);
            (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        }

        await using var read = sql.CreateDb();
        var found = (await new MediaFileRepository(read).FindAsync(saved.Code, Ct))!;

        found.Should().BeEquivalentTo(new { StorageKey = "shared/nowy.ogg", SizeBytes = 7L, OriginalFileName = "plik.ogg" });
        found.Vimeo.Should().BeEquivalentTo(new { VideoId = (string?)null, State = VimeoState.Pending, Attempts = 0, NextCheckAt = (DateTimeOffset?)now });
        found.Versions.Single().Should().BeEquivalentTo(new { StorageKey = saved.StorageKey, FileName = "plik.bin", SizeBytes = 100L, ReplacedBy = "redaktor-2", ReplacedAt = now });
    }

    [Fact]
    public async Task Labels_rights_and_the_bin_narrow_the_list()
    {
        var now = DateTimeOffset.UtcNow;
        var sleep = MediaLabel.FromStored("sen-qx9");
        var labelled = await SaveAsync("image/png", now, f => f.ChangeLabels([sleep, MediaLabel.FromStored("inna-qx9")], []));
        var expired = await SaveAsync("image/png", now.AddSeconds(1), f =>
        {
            f.ChangeLabels([sleep], []);
            f.SetRights("Jan Kowalski", "Agencja", "CC BY 4.0", Today.AddDays(-1));
            f.SetFocalPoint(FocalPoint.FromStored(0.25, 0.75));
        });
        var lasting = await SaveAsync("image/png", now.AddSeconds(2), f => f.SetRights(null, null, null, Today));
        var binned = await SaveAsync("image/png", now.AddSeconds(3), f =>
        {
            f.ChangeLabels([sleep], []);
            f.Delete(now, "redaktor-2");
        });
        var filter = Of(null) with { Among = [labelled.Id, expired.Id, lasting.Id, binned.Id] };
        await using var db = sql.CreateDb();
        var repository = new MediaFileRepository(db);
        async Task<IEnumerable<Guid>> In(MediaView view, MediaFilter of) => (await repository.ListAsync(of, view, MediaSort.Oldest, null, 10, Ct)).Select(f => f.Id);

        (await In(MediaView.All, filter with { Label = sleep })).Should().Equal(labelled.Id, expired.Id);
        (await In(MediaView.Expired, filter)).Should().Equal(expired.Id);
        (await In(MediaView.Bin, filter)).Should().Equal(binned.Id);
        (await repository.CountAsync(filter, Ct)).Should().Be(new MediaCounts(3, 3, 3, 0, 1, 1));
        (await repository.LabelsAsync(Ct)).Should().Contain([new MediaLabelCount("inna-qx9", 1), new MediaLabelCount("sen-qx9", 2)]);
        (await repository.FindAsync(binned.Code, Ct)).Should().BeNull();
        (await repository.FindInBinAsync(binned.Code, Ct))!.DeletedBy.Should().Be("redaktor-2");
        (await repository.FindManyAsync([binned.Code], Ct, withBin: true)).Should().ContainSingle();
        (await repository.FindAsync(expired.Code, Ct)).Should().BeEquivalentTo(
            new { Author = "Jan Kowalski", Source = "Agencja", License = "CC BY 4.0", RightsExpireOn = (DateOnly?)Today.AddDays(-1), FocalX = (double?)0.25, FocalY = (double?)0.75 });
    }

    [Fact]
    public async Task A_concurrent_change_is_a_conflict()
    {
        var saved = await SaveAsync("image/png", DateTimeOffset.UtcNow, f => f.SetTexts(Polish, "alt", null, null));
        await using var first = sql.CreateDb();
        await using var second = sql.CreateDb();
        var a = new MediaFileRepository(first);
        var b = new MediaFileRepository(second);
        var fileA = await a.FindAsync(saved.Code, Ct);
        var fileB = await b.FindAsync(saved.Code, Ct);

        fileA!.Delete(DateTimeOffset.UtcNow);
        (await a.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        fileB!.Delete(DateTimeOffset.UtcNow);
        var result = await b.SaveChangesAsync(Ct);

        result.TryGetFailure(out var failure).Should().BeTrue();
        failure!.Kind.Should().Be(FailureKind.Conflict);
    }

    [Fact]
    public async Task Two_editors_changing_the_labels_or_texts_of_one_file_at_once_meet_a_conflict()
    {
        var saved = await SaveAsync("image/png", DateTimeOffset.UtcNow);
        await using var first = sql.CreateDb();
        await using var second = sql.CreateDb();
        var a = new MediaFileRepository(first);
        var b = new MediaFileRepository(second);
        var fileA = await a.FindAsync(saved.Code, Ct);
        var fileB = await b.FindAsync(saved.Code, Ct);
        var label = MediaLabel.FromStored("kampania");

        fileA!.ChangeLabels([label], []);
        (await a.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        fileB!.SetTexts(Polish, "alt", null, null); // another part of the same file
        var result = await b.SaveChangesAsync(Ct);

        result.TryGetFailure(out var failure).Should().BeTrue();
        failure!.Kind.Should().Be(FailureKind.Conflict);
    }

    [Fact]
    public async Task A_worker_reads_again_a_file_changed_in_the_meantime_and_learns_that_a_deleted_one_is_gone()
    {
        var saved = await SaveAsync("audio/mpeg", DateTimeOffset.UtcNow, f => f.SendToVimeo(DateTimeOffset.UtcNow));
        await using var worker = sql.CreateDb();
        await using var editor = sql.CreateDb();
        var a = new MediaFileRepository(worker);
        var b = new MediaFileRepository(editor);
        var claimed = await a.FindAsync(saved.Code, Ct);
        var edited = await b.FindAsync(saved.Code, Ct);

        edited!.Rename("Inna nazwa.mp3");
        (await b.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        claimed!.VimeoUploadStarted("v1");
        (await a.SaveChangesAsync(Ct)).IsSuccess.Should().BeFalse();

        (await a.ReloadAsync(claimed, Ct)).Should().BeTrue();
        claimed.OriginalFileName.Should().Be(edited.OriginalFileName);
        claimed.Vimeo!.VideoId.Should().BeNull();
        claimed.VimeoUploadStarted("v1");
        (await a.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();

        b.Remove(edited);
        (await b.SaveChangesAsync(Ct)).IsSuccess.Should().BeFalse("wiersz zmienił worker");
        (await b.ReloadAsync(edited, Ct)).Should().BeTrue();
        b.Remove(edited);
        (await b.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        claimed.VimeoReady();
        (await a.SaveChangesAsync(Ct)).IsSuccess.Should().BeFalse();
        (await a.ReloadAsync(claimed, Ct)).Should().BeFalse();
    }
}
