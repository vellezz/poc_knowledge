using System.Collections.Concurrent;
using Media.Domain;
using Media.Infrastructure.Persistence;
using Media.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Media.IntegrationTests.Persistence;

public sealed class ClaimTests(SqlServerFixture sql) : IClassFixture<SqlServerFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(31);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The tests share the database and each needs to know every file that waits.
    public async ValueTask InitializeAsync()
    {
        await using var db = sql.CreateDb();
        await db.Files.IgnoreQueryFilters().ExecuteDeleteAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Two_workers_never_claim_the_same_file()
    {
        var waiting = await SaveAsync(20, Now);
        var claimed = new ConcurrentBag<string>();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (await ClaimAsync(Now) is { } file) claimed.Add(file.Code.Value);
        }, Ct)));

        claimed.Should().BeEquivalentTo(waiting);
    }

    [Fact]
    public async Task A_claim_that_was_not_finished_returns_after_its_lease()
    {
        var at = Now;
        var code = (await SaveAsync(1, at)).Single();

        (await ClaimAsync(at.AddTicks(-1))).Should().BeNull();
        (await ClaimAsync(at))!.Code.Value.Should().Be(code);
        (await ClaimAsync(at + Lease - TimeSpan.FromTicks(1))).Should().BeNull();
        (await ClaimAsync(at + Lease))!.Code.Value.Should().Be(code);
    }

    [Fact]
    public async Task A_claimed_file_can_be_saved_and_a_deleted_one_is_not_claimed()
    {
        var at = Now;
        await SaveAsync(1, at);
        await using var db = sql.CreateDb();
        var files = new MediaFileRepository(db);

        var file = (await files.ClaimForVimeoAsync(at, Lease, Ct))!;
        file.Vimeo!.NextCheckAt.Should().Be(at + Lease);
        file.Delete(at);
        (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();

        (await ClaimAsync(at + Lease)).Should().BeNull();
    }

    private async Task<MediaFile?> ClaimAsync(DateTimeOffset now)
    {
        await using var db = sql.CreateDb();
        return await new MediaFileRepository(db).ClaimForVimeoAsync(now, Lease, Ct);
    }

    private async Task<IReadOnlyList<string>> SaveAsync(int count, DateTimeOffset dueAt)
    {
        await using var db = sql.CreateDb();
        var files = new MediaFileRepository(db);
        List<string> codes = [];
        for (var i = 0; i < count; i++)
        {
            var code = MediaCode.New();
            MediaFile.Upload(code, $"shared/2026/12/a-{code}.mp3", MediaContentType.FromStored("audio/mpeg"), 10, "a.mp3", "redaktor-1", Now)
                .TryGetValue(out var file, out _).Should().BeTrue();
            file!.SendToVimeo(dueAt);
            files.Add(file);
            codes.Add(code.Value);
        }

        (await files.SaveChangesAsync(Ct)).IsSuccess.Should().BeTrue();
        return codes;
    }
}
