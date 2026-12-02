using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence.Library.ReadModel;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;

namespace Materials.IntegrationTests.Library;

/// <summary><c>POST /v1/me/events</c>: stan materiału, pozycja per język, idempotencja, listy, ocena, ulubione, outbox.</summary>
[Collection("app")]
public class ClientEventTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _user = fixture.User("user-1");
    private SeededContent _content = null!;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _content = await SeedContentAsync(fixture, "sen");
    }

    public ValueTask DisposeAsync()
    {
        _user.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Content_opened_creates_a_started_state_and_writes_ContentOpened_to_the_outbox()
    {
        var first = Opened(_content, T0);
        (await _user.PostAsync(first)).Should().Equal(EventResult.Applied(first.ClientEventId!.Value));

        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.Status.Should().Be(UserContentStatus.Started);
        state.FirstOpenedAt.Should().Be(T0);
        state.LastActivityAt.Should().Be(T0);
        state.ClientUpdatedAt.Should().Be(T0);
        state.LastVersionId.Should().Be(_content.VersionId);
        state.ProgressPercent.Should().Be(0);
        state.TimeSpentSec.Should().Be(0);

        var opened = (await OutboxAsync(fixture, "ContentOpened")).Single();
        opened.GetProperty("userId").GetString().Should().Be("user-1");
        opened.GetProperty("contentId").GetGuid().Should().Be(_content.ContentId);
        opened.GetProperty("versionId").GetGuid().Should().Be(_content.VersionId);
        opened.GetProperty("language").GetString().Should().Be("pl");
        opened.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0);
        opened.GetProperty("eventId").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task A_second_open_keeps_FirstOpenedAt_and_writes_another_ContentOpened()
    {
        await _user.PostAsync(Opened(_content, T0));
        await _user.PostAsync(Opened(_content, T0.AddHours(2)));

        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.FirstOpenedAt.Should().Be(T0);
        state.LastActivityAt.Should().Be(T0.AddHours(2));
        (await OutboxAsync(fixture, "ContentOpened")).Should().HaveCount(2);
    }

    [Fact]
    public async Task Progress_keeps_the_highest_percent_and_position_and_sums_the_time()
    {
        await _user.PostAsync(
            Progress(_content, T0, percent: 40, position: 400, delta: 30),
            Progress(_content, T0.AddMinutes(1), percent: 80, position: 800, delta: 40),
            Progress(_content, T0.AddMinutes(2), percent: 30, position: 300, delta: 50));

        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.ProgressPercent.Should().Be(80);
        state.MaxPosition.Should().Be(800);
        state.TimeSpentSec.Should().Be(120);
        state.Status.Should().Be(UserContentStatus.Started);
        state.FirstOpenedAt.Should().Be(T0);
        state.LastActivityAt.Should().Be(T0.AddMinutes(2));

        var positions = await Positions();
        positions.Should().ContainSingle().Which.Should().Be(("pl", 800));
        (await OutboxAsync(fixture, "ContentOpened")).Should().BeEmpty("postęp bez otwarcia tworzy stan, ale nie emituje ContentOpened");
    }

    [Fact]
    public async Task Position_is_kept_per_language_and_MaxPosition_follows_the_language_of_the_latest_event()
    {
        var en = await AddVersionAsync(fixture, _content.ContentId, "en");

        await _user.PostAsync(Progress(_content, T0, position: 500), Progress(en, T0.AddMinutes(1), position: 120));

        (await Positions()).Should().BeEquivalentTo([("pl", 500), ("en", 120)]);
        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastVersionId.Should().Be(en.VersionId, "wersja z najpóźniejszego zdarzenia");
        state.MaxPosition.Should().Be(120, "D9: najwyższa pozycja języka ostatnio czytanej wersji");

        // Starsze zdarzenie pl przychodzi później: podnosi pozycję pl, ale nie przełącza języka.
        await _user.PostAsync(Progress(_content, T0.AddSeconds(30), position: 700));

        (await Positions()).Should().BeEquivalentTo([("pl", 700), ("en", 120)]);
        state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastVersionId.Should().Be(en.VersionId);
        state.MaxPosition.Should().Be(120);

        // Nowsze otwarcie wersji pl (bez pozycji) wraca do najwyższej pozycji pl.
        await _user.PostAsync(Opened(_content, T0.AddMinutes(2)));

        state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastVersionId.Should().Be(_content.VersionId);
        state.MaxPosition.Should().Be(700);
    }

    [Fact]
    public async Task Events_of_a_batch_are_applied_in_OccurredAt_order_and_results_keep_the_request_order()
    {
        var en = await AddVersionAsync(fixture, _content.ContentId, "en");
        var late = Progress(_content, T0.AddMinutes(5), delta: 1);
        var early = Progress(en, T0, delta: 1);

        var results = await _user.PostAsync(late, early);

        results.Select(r => r.ClientEventId).Should().Equal(late.ClientEventId!.Value, early.ClientEventId!.Value);
        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastVersionId.Should().Be(_content.VersionId, "zdarzenie o późniejszym OccurredAt jest zastosowane jako ostatnie");
        state.FirstOpenedAt.Should().Be(T0);
    }

    [Fact]
    public async Task The_same_batch_sent_twice_is_duplicate_the_second_time_and_changes_nothing()
    {
        Ev[] batch =
        [
            Opened(_content, T0), Progress(_content, T0.AddMinutes(1), percent: 50, delta: 60),
            Check(_content, T0.AddMinutes(2), "l1", "i1", true), Rate(_content, T0.AddMinutes(3), 4),
            Favorite(_content, T0.AddMinutes(4)),
        ];
        (await _user.PostAsync(batch)).Should().OnlyContain(r => r.Status == "applied");
        var outbox = await OutboxCountAsync(fixture);
        var processed = await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct));

        var again = await _user.PostAsync(batch);

        again.Should().Equal(batch.Select(e => EventResult.Duplicate(e.ClientEventId!.Value)));
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(60);
        (await OutboxCountAsync(fixture)).Should().Be(outbox);
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(processed).And.Be(5);
    }

    [Fact]
    public async Task The_same_event_id_within_one_batch_is_applied_once()
    {
        var id = Guid.NewGuid();

        var results = await _user.PostAsync(Progress(_content, T0, delta: 10, id: id), Progress(_content, T0, delta: 10, id: id));

        results.Should().Equal(EventResult.Applied(id), EventResult.Duplicate(id));
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(10);
    }

    [Fact]
    public async Task The_same_client_event_id_from_two_users_is_two_different_events()
    {
        using var other = fixture.User("user-2");
        var id = Guid.NewGuid();

        (await _user.PostAsync(Progress(_content, T0, delta: 10, id: id))).Single().Status.Should().Be("applied");
        (await other.PostAsync(Progress(_content, T0, delta: 20, id: id))).Single().Status.Should().Be("applied");

        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(10);
        (await StateAsync(fixture, "user-2", _content.ContentId)).TimeSpentSec.Should().Be(20);
    }

    [Fact]
    public async Task Checklist_item_is_stored_and_a_newer_uncheck_overrides_but_an_older_event_does_not()
    {
        await _user.PostAsync(Check(_content, T0, "l1", "i1", true));
        (await BlockStates()).Should().Equal(("l1", "i1", true, T0));

        await _user.PostAsync(Check(_content, T0.AddMinutes(1), "l1", "i1", false));
        (await BlockStates()).Should().Equal(("l1", "i1", false, T0.AddMinutes(1)));

        var stale = Check(_content, T0.AddSeconds(30), "l1", "i1", true);
        (await _user.PostAsync(stale)).Should().Equal(EventResult.Applied(stale.ClientEventId!.Value));
        (await BlockStates()).Should().Equal(("l1", "i1", false, T0.AddMinutes(1)));
    }

    [Fact]
    public async Task Checklist_item_outside_the_version_checklists_is_ignored()
    {
        var unknownItem = Check(_content, T0, "l1", "i9", true);
        var unknownBlock = Check(_content, T0, "x1", "i1", true);

        (await _user.PostAsync(unknownItem, unknownBlock)).Should().Equal(
            EventResult.Ignored(unknownItem.ClientEventId!.Value, "unknown_checklist_item"),
            EventResult.Ignored(unknownBlock.ClientEventId!.Value, "unknown_checklist_item"));
        (await BlockStates()).Should().BeEmpty();
    }

    [Fact]
    public async Task Rating_is_stored_overwritten_and_emits_ContentRated()
    {
        await _user.PostAsync(Rate(_content, T0, 4));
        await _user.PostAsync(Rate(_content, T0.AddMinutes(1), 2));

        var rating = await fixture.WithActivityAsync(db => db.ContentRatings.AsNoTracking().SingleAsync(Ct));
        (rating.UserId, rating.ContentId, rating.Rating, rating.At).Should().Be(("user-1", _content.ContentId, 2, T0.AddMinutes(1)));
        var events = await OutboxAsync(fixture, "ContentRated");
        events.Select(e => e.GetProperty("rating").GetInt32()).Should().Equal(4, 2);
        events.Should().OnlyContain(e => e.GetProperty("userId").GetString() == "user-1" && e.GetProperty("contentId").GetGuid() == _content.ContentId);
    }

    [Fact]
    public async Task An_older_rating_arriving_later_is_applied_without_changing_the_newer_one()
    {
        await _user.PostAsync(Rate(_content, T0.AddMinutes(1), 5));
        var older = Rate(_content, T0, 1);

        (await _user.PostAsync(older)).Should().Equal(EventResult.Applied(older.ClientEventId!.Value));

        (await fixture.WithActivityAsync(db => db.ContentRatings.AsNoTracking().SingleAsync(Ct))).Rating.Should().Be(5);
        (await OutboxAsync(fixture, "ContentRated")).Should().ContainSingle();
    }

    [Fact]
    public async Task Favorite_added_twice_keeps_one_row_and_one_event_and_removal_deletes_the_row()
    {
        await _user.PostAsync(Favorite(_content, T0));
        await _user.PostAsync(Favorite(_content, T0.AddMinutes(1)));

        var favorite = await fixture.WithActivityAsync(db => db.Favorites.AsNoTracking().SingleAsync(Ct));
        (favorite.UserId, favorite.ContentId, favorite.AddedAt).Should().Be(("user-1", _content.ContentId, T0));
        var added = (await OutboxAsync(fixture, "FavoriteAdded")).Single();
        added.GetProperty("contentId").GetGuid().Should().Be(_content.ContentId);
        added.GetProperty("userId").GetString().Should().Be("user-1");

        var removed = Favorite(_content, T0.AddMinutes(2), added: false);
        (await _user.PostAsync(removed)).Should().Equal(EventResult.Applied(removed.ClientEventId!.Value));

        (await fixture.WithActivityAsync(db => db.Favorites.CountAsync(Ct))).Should().Be(0);
        (await OutboxCountAsync(fixture)).Should().Be(1, "usunięcie z ulubionych nie emituje zdarzenia");
    }

    [Fact]
    public async Task Activity_events_reach_the_transport_through_the_dispatcher()
    {
        var transport = new Outbox.RecordingTransport();
        await using var host = fixture.WithServices(s => s.AddSingleton<Materials.Infrastructure.Outbox.IEventTransport>(transport));
        var published = new List<object>();
        transport.OnPublish = (_, message, _) =>
        {
            published.Add(message);
            return Task.CompletedTask;
        };
        await _user.PostAsync(Opened(_content, T0), Favorite(_content, T0));

        var delivered = await host.Services.GetRequiredService<Materials.Infrastructure.Outbox.OutboxDispatcher>().DispatchOnceAsync(Ct);

        delivered.Should().Be(2);
        published.Should().ContainSingle(m => m is Materials.Contracts.ContentOpened);
        published.Should().ContainSingle(m => m is Materials.Contracts.FavoriteAdded);
        (await fixture.WithActivityAsync(db => db.OutboxMessages.CountAsync(m => m.SentAt == null, Ct))).Should().Be(0);
    }

    private Task<List<(string Language, int Position)>> Positions()
        => fixture.WithActivityAsync(async db => (await db.UserContentPositions.AsNoTracking()
                .Where(p => p.UserId == "user-1" && p.ContentId == _content.ContentId).ToListAsync(Ct))
            .Select(p => (p.Language, p.Position)).ToList());

    private Task<List<(string BlockId, string ItemId, bool Done, DateTimeOffset At)>> BlockStates()
        => fixture.WithActivityAsync(async db => (await db.BlockStates.AsNoTracking()
                .Where(b => b.UserId == "user-1" && b.ContentId == _content.ContentId).ToListAsync(Ct))
            .Select(b => (b.BlockId, b.ItemId, b.Done, b.At)).ToList());
}
