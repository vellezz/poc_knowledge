using System.Net;
using System.Text;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Activity.ActivityApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Złe wartości, nieznane materiały i obce experience dają <c>ignored</c> z kodem (nigdy 500), a reszta partii jest
/// stosowana; zła partia jako całość to 400; uwierzytelnienie; zegar klienta.
/// </summary>
[Collection("app")]
public class ClientEventValidationTests(MaterialsAppFixture fixture) : IAsyncLifetime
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

    public static TheoryData<string> InvalidEvents =>
    [
        "progress-150", "progress-minus-1", "position-minus-1", "delta-negative", "delta-over-a-day",
        "rating-0", "rating-6", "rating-missing", "opened-no-version", "progress-no-content",
        "checklist-no-done", "checklist-no-item", "favorite-no-content", "version-of-another-content",
    ];

    [Theory]
    [MemberData(nameof(InvalidEvents))]
    public async Task An_invalid_value_is_ignored_and_the_rest_of_the_batch_is_applied(string kind)
    {
        var other = await SeedContentAsync(fixture, "inny");
        var invalid = kind switch
        {
            "progress-150" => Progress(_content, T0, percent: 150),
            "progress-minus-1" => Progress(_content, T0, percent: -1),
            "position-minus-1" => Progress(_content, T0, position: -1),
            "delta-negative" => Progress(_content, T0, delta: -1),
            "delta-over-a-day" => Progress(_content, T0, delta: 86_401),
            "rating-0" => Rate(_content, T0, 0),
            "rating-6" => Rate(_content, T0, 6),
            "rating-missing" => Rate(_content, T0, 1) with { Rating = null },
            "opened-no-version" => Opened(_content, T0) with { VersionId = null },
            "progress-no-content" => Progress(_content, T0, delta: 1) with { ContentId = null },
            "checklist-no-done" => Check(_content, T0, "l1", "i1", true) with { Done = null },
            "checklist-no-item" => Check(_content, T0, "l1", "i1", true) with { ItemId = null },
            "favorite-no-content" => Favorite(_content, T0) with { ContentId = null },
            "version-of-another-content" => Progress(_content, T0, delta: 1) with { VersionId = other.VersionId },
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var valid = Progress(_content, T0, delta: 7);

        var results = await _user.PostAsync(invalid, valid);

        results.Should().Equal(EventResult.Ignored(invalid.ClientEventId!.Value, "invalid_value"), EventResult.Applied(valid.ClientEventId!.Value));
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(7);
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.Select(p => p.ClientEventId).ToListAsync(Ct)))
            .Should().Equal(valid.ClientEventId!.Value);
    }

    [Fact]
    public async Task The_boundary_values_are_accepted()
    {
        var results = await _user.PostAsync(
            Progress(_content, T0, percent: 0, position: 0, delta: 0), Progress(_content, T0, percent: 100, delta: 86_400),
            Rate(_content, T0, 1), Rate(_content, T0.AddSeconds(1), 5));

        results.Should().OnlyContain(r => r.Status == "applied");
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(86_400);
    }

    [Fact]
    public async Task Long_checklist_ids_up_to_200_characters_are_stored_and_longer_ones_are_invalid()
    {
        // Markdown nie ogranicza długości id; kolumna ma 200 znaków, dłuższe id nie może skończyć się błędem 500.
        var block = new string('b', 200);
        var item = new string('i', 150);
        var tooLong = new string('x', 201);
        var body = $$"""{"blocks":[{"type":"checklist","id":"{{block}}","items":[{"id":"{{item}}"}]},{"type":"checklist","id":"{{tooLong}}","items":[{"id":"i1"}]}]}""";
        var content = await SeedContentAsync(fixture, "dlugie-id", body: body);
        var ok = Check(content, T0, block, item, true);
        var invalid = Check(content, T0, tooLong, "i1", true);

        (await _user.PostAsync(ok, invalid)).Should().Equal(
            EventResult.Applied(ok.ClientEventId!.Value), EventResult.Ignored(invalid.ClientEventId!.Value, "invalid_value"));
        (await fixture.WithActivityAsync(db => db.BlockStates.SingleAsync(Ct))).BlockId.Should().Be(block);
    }

    [Fact]
    public async Task Unknown_never_published_and_deleted_contents_are_ignored_as_unknown_content()
    {
        var draft = await SeedContentAsync(fixture, "szkic", state: VersionState.Draft, everPublished: false);
        var deleted = await SeedContentAsync(fixture, "usuniety", deleted: true);
        var ghost = new SeededContent(Guid.NewGuid(), Guid.NewGuid(), "pl");
        Ev[] events =
        [
            Opened(ghost, T0), Progress(draft, T0, delta: 1), Opened(deleted, T0), Rate(ghost, T0, 3), Favorite(draft, T0),
            Favorite(deleted, T0), Check(ghost, T0, "l1", "i1", true),
        ];

        var results = await _user.PostAsync(events);

        results.Should().Equal(events.Select(e => EventResult.Ignored(e.ClientEventId!.Value, "unknown_content")));
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(0);
        (await OutboxCountAsync(fixture)).Should().Be(0);
    }

    [Fact]
    public async Task A_withdrawn_once_published_version_still_accepts_queued_offline_events()
    {
        var superseded = await SeedContentAsync(fixture, "stary", state: VersionState.Withdrawn);

        var results = await _user.PostAsync(Progress(superseded, T0, percent: 20), Rate(superseded, T0, 5));

        results.Should().OnlyContain(r => r.Status == "applied");
    }

    [Fact]
    public async Task Content_of_another_experience_is_ignored_as_not_in_experience()
    {
        var fizjo = await SeedContentAsync(fixture, "fizjo-tylko", experience: "fizjo");
        Ev[] events = [Opened(fizjo, T0), Progress(fizjo, T0, delta: 1), Rate(fizjo, T0, 2), Favorite(fizjo, T0), Check(fizjo, T0, "l1", "i1", true)];

        var results = await _user.PostAsync(events);

        results.Should().Equal(events.Select(e => EventResult.Ignored(e.ClientEventId!.Value, "not_in_experience")));
        using var fizjoUser = fixture.User("user-1", experience: "fizjo");
        (await fizjoUser.PostAsync(Progress(fizjo, T0, delta: 1))).Single().Status.Should().Be("applied");
    }

    [Fact]
    public async Task Course_events_for_unknown_courses_and_unknown_types_are_ignored_and_neither_is_recorded()
    {
        // Task 12: typy kursów są obsługiwane (wcześniej unsupported_type); nieznany kurs i brak zapisu to ignored.
        var enrolled = new Ev(Guid.NewGuid(), "course_enrolled", T0, CourseId: Guid.NewGuid(), CourseVersionId: Guid.NewGuid());
        var lesson = new Ev(Guid.NewGuid(), "lesson_opened", T0, CourseId: Guid.NewGuid(), LessonId: Guid.NewGuid());
        var unknown = new Ev(Guid.NewGuid(), "teleported", T0, _content.ContentId);

        var results = await _user.PostAsync(enrolled, lesson, unknown);

        results.Should().Equal(
            EventResult.Ignored(enrolled.ClientEventId!.Value, "unknown_course"),
            EventResult.Ignored(lesson.ClientEventId!.Value, "not_enrolled"),
            EventResult.Ignored(unknown.ClientEventId!.Value, "unknown_type"));
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(0);
        (await _user.PostAsync(enrolled)).Single().Status.Should().Be("ignored", "nie zapisane, więc nie duplicate");
    }

    [Fact]
    public async Task An_ignored_event_is_not_recorded_so_a_corrected_retry_is_applied()
    {
        var id = Guid.NewGuid();
        (await _user.PostAsync(Progress(_content, T0, percent: 150, id: id))).Single().Status.Should().Be("ignored");

        (await _user.PostAsync(Progress(_content, T0, percent: 50, id: id))).Single().Status.Should().Be("applied");
    }

    [Fact]
    public async Task An_older_OccurredAt_does_not_move_LastActivityAt_backwards()
    {
        await _user.PostAsync(Progress(_content, T0.AddHours(1), delta: 1));
        await _user.PostAsync(Progress(_content, T0, delta: 1));

        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastActivityAt.Should().Be(T0.AddHours(1));
        state.ClientUpdatedAt.Should().Be(T0.AddHours(1));
        state.FirstOpenedAt.Should().Be(T0);
        state.TimeSpentSec.Should().Be(2);
    }

    [Fact]
    public async Task A_future_OccurredAt_is_clamped_to_the_server_clock()
    {
        var before = DateTimeOffset.UtcNow;
        await _user.PostAsync(Opened(_content, DateTimeOffset.UtcNow.AddDays(30)));
        var after = DateTimeOffset.UtcNow;

        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.LastActivityAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        (await OutboxAsync(fixture, "ContentOpened")).Single().GetProperty("occurredAt").GetDateTimeOffset()
            .Should().Be(state.LastActivityAt);
    }

    [Fact]
    public async Task A_token_without_sub_is_401()
    {
        using var client = fixture.CreateClient(new TestIdentity([TestIdentity.ScopeClaim(TestIdentity.ReaderScopes)], Experience: "mental"));

        var response = await SendAsync(client, new { events = new[] { Progress(_content, T0, delta: 1) } });

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task A_sub_longer_than_64_characters_is_401_and_two_experiences_are_400_invalid_experience()
    {
        using var longSub = fixture.CreateClient(TestIdentity.Reader(new string('u', 65), "mental", "pl"));
        using var twoExperiences = fixture.CreateClient(TestIdentity.ReaderWith("mental,fizjo", null, "user-1"));
        var body = new { events = new[] { Progress(_content, T0, delta: 1) } };

        await (await SendAsync(longSub, body)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await (await SendAsync(twoExperiences, body)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        (await fixture.WithActivityAsync(db => db.UserContentStates.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task Anonymous_is_401_and_a_panel_token_is_403()
    {
        using var anonymous = fixture.CreateAnonymousClient();
        using var panel = fixture.CreateClient(TestIdentity.Admin("operator"));

        await (await SendAsync(anonymous, new { events = Array.Empty<Ev>() })).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await (await SendAsync(panel, new { events = Array.Empty<Ev>() })).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task More_than_200_events_is_400_and_nothing_is_applied()
    {
        var events = Enumerable.Range(0, 201).Select(i => Progress(_content, T0, delta: 1)).ToArray();

        await (await SendAsync(_user, new { events })).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_batch");
        (await fixture.WithActivityAsync(db => db.UserContentStates.CountAsync(Ct))).Should().Be(0);
        (await _user.PostAsync(events[..200])).Should().HaveCount(200).And.OnlyContain(r => r.Status == "applied");
    }

    public static TheoryData<string> MalformedBatches =>
    [
        "not json",
        "{}",
        """{"events":null}""",
        """{"events":[{"type":"progress","occurredAt":"2026-11-01T10:00:00Z"}]}""",
        """{"events":[{"clientEventId":"00000000-0000-0000-0000-000000000000","type":"progress","occurredAt":"2026-11-01T10:00:00Z"}]}""",
        """{"events":[{"clientEventId":"6d1f1c2e-0000-0000-0000-000000000001","occurredAt":"2026-11-01T10:00:00Z"}]}""",
        """{"events":[{"clientEventId":"6d1f1c2e-0000-0000-0000-000000000001","type":"progress"}]}""",
        """{"events":[null]}""",
        """{"events":[{"clientEventId":"6d1f1c2e-0000-0000-0000-000000000001","type":"progress","occurredAt":"2026-11-01T10:00:00Z","progressPercent":"dużo"}]}""",
    ];

    [Theory]
    [MemberData(nameof(MalformedBatches))]
    public async Task A_malformed_batch_is_400(string body)
    {
        var response = await _user.PostAsync(Routes.Me.Events, new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, text);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty("code").GetString()
            .Should().BeOneOf("invalid_batch", "bad_request"); // nieczytelny JSON odrzuca już wiązanie (bad_request)
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task An_empty_batch_is_200_with_no_results()
        => (await _user.PostAsync()).Should().BeEmpty();

    [Fact]
    public async Task A_body_over_one_megabyte_is_413()
    {
        var padding = new string(' ', 1024 * 1024);
        var body = $$"""{"events":[]{{padding}}}""";

        var response = await _user.PostAsync(Routes.Me.Events, new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
    }
}
