using Materials.Application.BuildingBlocks;
using Materials.Application.Features.Library.ClientEvents.IngestClientEvents;
using Materials.Application.Tests.Fakes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;

namespace Materials.Application.Tests.Features.Library;

public class IngestClientEventsTests
{
    private static readonly DateTimeOffset At = FakeClock.T0.AddMinutes(-30);
    private static readonly Guid ContentId = Guid.NewGuid();

    private readonly PipelineHarness _app = new();

    public IngestClientEventsTests() => _app.User.Subject = "user-1";

    private static ClientEventInput Event(string type, DateTimeOffset at, Guid? contentId = null, Guid? versionId = null, int? percent = null,
        int? delta = null, int? rating = null, Guid? id = null)
        => new(id ?? Guid.NewGuid(), type, at, contentId, versionId, percent, null, delta, null, null, null, rating, null, null, null);

    [Fact]
    public async Task Events_are_applied_in_time_order_and_answered_in_request_order()
    {
        var version = _app.Catalog.Version(ContentId);
        var late = Event(ClientEventTypes.Progress, At.AddMinutes(1), ContentId, version.VersionId, percent: 40);
        var early = Event(ClientEventTypes.ContentOpened, At, ContentId, version.VersionId);

        var results = (await _app.SendAsync(new IngestClientEventsCommand("mental", [late, early]))).Ok();

        results.Should().Equal(ClientEventResult.Applied(late.ClientEventId!.Value), ClientEventResult.Applied(early.ClientEventId!.Value));
        var progress = _app.Progresses.Items.Should().ContainSingle().Subject;
        (progress.FirstOpenedAt, progress.LastActivityAt, progress.ProgressPercent).Should().Be((At, At.AddMinutes(1), 40));
    }

    [Fact]
    public async Task A_resent_event_is_a_duplicate_without_a_command_and_the_same_id_twice_in_a_batch_is_applied_once()
    {
        var version = _app.Catalog.Version(ContentId);
        var id = Guid.NewGuid();
        var progress = Event(ClientEventTypes.Progress, At, ContentId, version.VersionId, delta: 10, id: id);

        (await _app.SendAsync(new IngestClientEventsCommand("mental", [progress, progress]))).Ok()
            .Should().Equal(ClientEventResult.Applied(id), ClientEventResult.Duplicate(id));
        _app.UnitOfWork.Log.Clear();
        (await _app.SendAsync(new IngestClientEventsCommand("mental", [progress]))).Ok().Should().Equal(ClientEventResult.Duplicate(id));

        _app.UnitOfWork.Log.Should().BeEmpty("znany znacznik kończy zdarzenie przed komendą");
        _app.Progresses.Items.Single().TimeSpentSec.Should().Be(10);
    }

    [Fact]
    public async Task Unknown_types_missing_fields_out_of_range_values_and_catalog_refusals_are_ignored_with_a_reason()
    {
        var version = _app.Catalog.Version(ContentId);
        ClientEventInput[] events =
        [
            Event("liked", At),
            Event(ClientEventTypes.Progress, At, ContentId),
            Event(ClientEventTypes.Progress, At, ContentId, version.VersionId, percent: 101),
            Event(ClientEventTypes.Rating, At, ContentId, rating: 6),
            Event(ClientEventTypes.FavoriteAdded, At, Guid.NewGuid()),
        ];

        var results = (await _app.SendAsync(new IngestClientEventsCommand("mental", events))).Ok();

        results.Select(r => (r.Status, r.Reason)).Should().Equal(
            ("ignored", "unknown_type"), ("ignored", "invalid_value"), ("ignored", "invalid_value"), ("ignored", "invalid_value"),
            ("ignored", "unknown_content"));
        _app.Processed.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("uuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuuu")]
    public async Task A_user_without_a_well_formed_sub_is_401_before_the_experience_and_the_batch(string? subject)
    {
        _app.User.Subject = subject;

        var result = await _app.SendAsync(new IngestClientEventsCommand("dieta", null));

        (result.Failure!.Kind, result.Failure.Code).Should().Be((FailureKind.Unauthorized, "unauthorized"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("dieta")]
    [InlineData("mental,fizjo")]
    public async Task An_experience_outside_the_dictionary_is_400_invalid_experience_before_the_batch(string? experience)
    {
        var result = await _app.SendAsync(new IngestClientEventsCommand(experience, null));

        (result.Failure!.Kind, result.Failure.Code).Should().Be((FailureKind.BadRequest, "invalid_experience"));
        _app.Processed.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task A_batch_without_events_or_over_the_limit_is_400_invalid_batch()
    {
        (await _app.SendAsync(new IngestClientEventsCommand("mental", null))).Failure!.Code.Should().Be(ClientEventBatchErrors.InvalidBatchCode);
        var tooMany = Enumerable.Range(0, IngestClientEventsCommand.MaxEvents + 1).Select(_ => Event("liked", At)).ToList();
        (await _app.SendAsync(new IngestClientEventsCommand("mental", tooMany))).Failure.Should().Be(ClientEventBatchErrors.TooLarge);
    }

    [Fact]
    public async Task A_batch_names_every_event_field_that_is_missing()
    {
        ClientEventInput?[] events =
        [
            Event(ClientEventTypes.FavoriteAdded, At, ContentId),
            Event(ClientEventTypes.FavoriteAdded, At, ContentId) with { ClientEventId = Guid.Empty, Type = "" },
            Event(ClientEventTypes.FavoriteAdded, At, ContentId) with { OccurredAt = null },
            null,
        ];

        var failure = (await _app.SendAsync(new IngestClientEventsCommand("mental", events))).Failure!;

        (failure.Kind, failure.Code).Should().Be((FailureKind.BadRequest, ClientEventBatchErrors.InvalidBatchCode));
        failure.Errors.Select(e => (e.Field, e.Code)).Should().Equal(
            ("events[1].clientEventId", "required"), ("events[1].type", "required"), ("events[2].occurredAt", "required"),
            ("events[3].clientEventId", "required"), ("events[3].type", "required"), ("events[3].occurredAt", "required"));
        _app.Favorites.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task An_event_that_loses_every_race_stops_the_batch_and_earlier_events_stay()
    {
        _app.Catalog.Version(ContentId);
        var first = Event(ClientEventTypes.FavoriteAdded, At, ContentId);
        var second = Event(ClientEventTypes.Rating, At.AddMinutes(1), ContentId, rating: 3);
        _app.UnitOfWork.Saving.Add(() =>
        {
            for (var attempt = 0; attempt < 10; attempt++)
                _app.UnitOfWork.SaveFailures.Enqueue(new ConcurrencyConflictException(new InvalidOperationException()));
        });

        var result = await _app.SendAsync(new IngestClientEventsCommand("mental", [first, second]));

        result.Failure.Should().Be(ClientEventBatchErrors.RetryLater);
        _app.Favorites.Items.Should().ContainSingle();
        _app.Processed.Items.Select(p => p.ClientEventId).Should().Equal(first.ClientEventId!.Value);
        _app.Ratings.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Each_event_is_its_own_transaction_for_the_user_of_the_token()
    {
        var version = _app.Catalog.Version(ContentId);

        await _app.SendAsync(new IngestClientEventsCommand("mental", [
            Event(ClientEventTypes.ContentOpened, At, ContentId, version.VersionId),
            Event(ClientEventTypes.Progress, At.AddMinutes(1), ContentId, version.VersionId, delta: 5),
        ]));

        _app.UnitOfWork.Log.Should().Equal("begin", "save", "commit", "begin", "save", "commit");
        _app.Processed.Items.Should().HaveCount(2).And.OnlyContain(p => p.UserId == UserId.Create("user-1").Ok());
    }
}
