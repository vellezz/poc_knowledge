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

    private async Task<MediaFile> SaveAsync(string contentType, DateTimeOffset createdAt, Action<MediaFile>? describe = null)
    {
        var code = MediaCode.New();
        var upload = MediaFile.Upload(code, $"shared/2026/12/plik-{code}.bin", MediaContentType.Create(contentType).TryGetValue(out var t, out _) ? t : default,
            100, "plik.bin", "redaktor-1", createdAt);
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
        (await new MediaFileRepository(read).ListAsync(MediaKind.Video, null, null, 10, Ct)).Should().ContainSingle().Which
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
        var first = await repository.ListAsync(MediaKind.Attachment, null, null, 1, Ct);
        var next = await repository.ListAsync(MediaKind.Attachment, null, new MediaPageKey(first[0].CreatedAt, first[0].Id), 1, Ct);

        first.Single().Id.Should().Be(newer.Id);
        next.Single().Id.Should().Be(older.Id);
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
}
