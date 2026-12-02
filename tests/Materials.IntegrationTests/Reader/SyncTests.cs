using System.Net;
using System.Text.Json;
using Materials.Application.Paging;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Reader;

/// <summary>Synchronizacja różnicowa materiałów: pełny stan, zmiany i usunięcia od tokenu, kontynuacja dużych zmian.</summary>
[Collection("app")]
public class SyncTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.Reader();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<JsonElement> SyncAsync(string? since = null)
        => await _reader.ReadOkAsync(since is null ? Routes.Catalog.Sync : $"{Routes.Catalog.Sync}?since={Uri.EscapeDataString(since)}");

    private static List<Guid> Changed(JsonElement sync) => sync.GetProperty("changed").EnumerateArray().Ids();

    private static List<Guid> Removed(JsonElement sync) => [.. sync.GetProperty("removed").EnumerateArray().Select(e => e.GetGuid())];

    private static string Next(JsonElement sync) => sync.GetProperty("next").GetString()!;

    [Fact]
    public async Task Without_since_sync_returns_everything_visible_and_nothing_removed()
    {
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        var (b, _) = await PublishAsync(_operator, "b", Publishable("B"));
        await PublishAsync(_operator, "fizjo", Publishable("F", "Treść.", "fizjo"));

        var sync = await SyncAsync();

        Changed(sync).Should().BeEquivalentTo([a, b]);
        Removed(sync).Should().BeEmpty();
        Next(sync).Should().NotBeNullOrEmpty();
        var summary = sync.GetProperty("changed").EnumerateArray().First();
        summary.GetProperty("slug").GetString().Should().NotBeNull();
        summary.GetProperty("versionId").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task After_since_changed_has_later_publications_removed_has_later_withdrawals_and_deletions_and_unchanged_is_skipped()
    {
        var (unchanged, _) = await PublishAsync(_operator, "bez-zmian", Publishable("Bez zmian"));
        var (withdrawn, withdrawnVersion) = await PublishAsync(_operator, "wycofany", Publishable("Wycofany"));
        var (deleted, _) = await PublishAsync(_operator, "usuniety", Publishable("Usunięty"));
        var (republished, _) = await PublishAsync(_operator, "nowa-wersja", Publishable("Wersja 1"));
        var since = Next(await SyncAsync());

        var (added, _) = await PublishAsync(_operator, "nowy", Publishable("Nowy"));
        await WithdrawAsync(_operator, withdrawnVersion);
        await DeleteContentAsync(_operator, deleted);
        await PublishVersionAsync(_operator, republished, Publishable("Wersja 2"));

        var sync = await SyncAsync(since);

        Changed(sync).Should().BeEquivalentTo([added, republished]);
        Removed(sync).Should().BeEquivalentTo([withdrawn, deleted]);
        Changed(sync).Should().NotContain(unchanged);
        sync.GetProperty("changed").EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == republished)
            .GetProperty("title").GetString().Should().Be("Wersja 2");

        var immediately = await SyncAsync(Next(sync));
        Changed(immediately).Should().BeEmpty();
        Removed(immediately).Should().BeEmpty();
    }

    [Fact]
    public async Task A_new_version_without_the_readers_experience_removes_the_content_for_that_reader()
    {
        var (contentId, _) = await PublishAsync(_operator, "sen", Publishable("Sen"));
        var since = Next(await SyncAsync());

        await PublishVersionAsync(_operator, contentId, Publishable("Sen", "Treść.", "fizjo"));

        var sync = await SyncAsync(since);
        Changed(sync).Should().BeEmpty();
        Removed(sync).Should().Equal(contentId);

        using var fizjo = fixture.Reader("fizjo");
        Changed(await fizjo.ReadOkAsync($"{Routes.Catalog.Sync}?since={Uri.EscapeDataString(since)}")).Should().Equal(contentId);
    }

    [Fact]
    public async Task A_withdrawn_content_republished_after_since_is_changed_not_removed()
    {
        var (contentId, versionId) = await PublishAsync(_operator, "sen", Publishable("Sen"));
        var since = Next(await SyncAsync());

        await WithdrawAsync(_operator, versionId);
        await PublishVersionAsync(_operator, contentId, Publishable("Sen 2"));

        var sync = await SyncAsync(since);
        Changed(sync).Should().Equal(contentId);
        Removed(sync).Should().BeEmpty();
    }

    [Fact]
    public async Task A_withdrawal_in_another_language_does_not_remove_the_content()
    {
        var (contentId, _) = await PublishAsync(_operator, "sen", Publishable("Sen"));
        var english = await PublishVersionAsync(_operator, contentId, Publishable("Sleep"), "en");
        var since = Next(await SyncAsync());

        await WithdrawAsync(_operator, english);

        var sync = await SyncAsync(since);
        Removed(sync).Should().BeEmpty();
        Changed(sync).Should().BeEmpty();
    }

    [Theory]
    [InlineData("nie-token")]
    [InlineData("e30")]
    public async Task A_malformed_token_is_400(string token)
        => await (await _reader.GetAsync($"{Routes.Catalog.Sync}?since={token}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");

    [Fact]
    public async Task A_list_cursor_is_not_a_sync_token()
    {
        await InsertManyPublishedAsync(fixture, "m", 2);
        var cursor = (await _reader.ReadOkAsync($"{Routes.Catalog.Contents}?limit=1")).NextCursor()!;

        await (await _reader.GetAsync($"{Routes.Catalog.Sync}?since={cursor}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        await (await _reader.GetAsync($"{Routes.Catalog.Sync}?since={Cursor.Encode("sync", Guid.Empty)}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
    }

    [Fact]
    public async Task More_than_500_changes_are_split_and_next_continues_without_repeats_or_gaps()
    {
        var since = Next(await SyncAsync());
        var (removedId, removedVersion) = await PublishAsync(_operator, "wycofany", Publishable("Wycofany"));
        await WithdrawAsync(_operator, removedVersion);
        // Wstawione po `since`, więc ich rowversion jest w oknie; czas publikacji nie ma znaczenia dla synchronizacji.
        var ids = await InsertManyPublishedAsync(fixture, "m", 1203);

        var first = await SyncAsync(since);
        Changed(first).Should().HaveCount(500);
        Removed(first).Should().Equal(removedId);

        var second = await SyncAsync(Next(first));
        Changed(second).Should().HaveCount(500);
        Removed(second).Should().BeEmpty("usunięcia przychodzą w pierwszej części");

        // Materiał opublikowany w trakcie pobierania części przyjdzie w kolejnej synchronizacji, nie w tej.
        var (late, _) = await PublishAsync(_operator, "pozny", Publishable("Późny"));

        var third = await SyncAsync(Next(second));
        Changed(third).Should().HaveCount(203);

        Changed(first).Concat(Changed(second)).Concat(Changed(third)).Should().OnlyHaveUniqueItems().And.BeEquivalentTo(ids);

        var after = await SyncAsync(Next(third));
        Changed(after).Should().Equal(late);
        Changed(await SyncAsync(Next(after))).Should().BeEmpty();
    }

    [Fact]
    public async Task A_full_sync_of_more_than_500_is_split_too()
    {
        var ids = await InsertManyPublishedAsync(fixture, "m", 501);

        var first = await SyncAsync();
        Changed(first).Should().HaveCount(500);
        var second = await SyncAsync(Next(first));
        Changed(second).Should().HaveCount(1);
        Changed(first).Concat(Changed(second)).Should().BeEquivalentTo(ids);
        Changed(await SyncAsync(Next(second))).Should().BeEmpty();
    }
}
