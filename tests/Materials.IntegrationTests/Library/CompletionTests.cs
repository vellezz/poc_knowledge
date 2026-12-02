using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Domain.Library.Progress;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Ukończenie materiału wg warunków wersji: próg czytania (procent, opcjonalnie minimalny czas) i wymagane quizy.
/// <c>ContentCompleted</c> wychodzi raz na użytkownika i materiał; ukończenie jest wspólne dla języków i się nie cofa.
/// </summary>
[Collection("app")]
public class CompletionTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly Guid Quiz1 = Guid.Parse("0198b000-0000-7000-8000-000000000001");
    private static readonly Guid Quiz2 = Guid.Parse("0198b000-0000-7000-8000-000000000002");

    private readonly HttpClient _user = fixture.User("user-1");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _user.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Reading_threshold_needs_both_percent_and_time_and_ContentCompleted_is_written_once_with_the_version_language()
    {
        var content = await SeedRuleAsync(fixture, "sen", percent: 80, minSec: 60);

        await _user.PostAsync(Progress(content, T0, percent: 80, delta: 30));

        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Started, "80% bez 60 s nie spełnia progu");
        state.CompletedAt.Should().BeNull();
        (await OutboxAsync(fixture, "ContentCompleted")).Should().BeEmpty();

        await _user.PostAsync(Progress(content, T0.AddMinutes(1), delta: 30));

        state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddMinutes(1));
        var completed = (await OutboxAsync(fixture, "ContentCompleted")).Single();
        completed.GetProperty("userId").GetString().Should().Be("user-1");
        completed.GetProperty("contentId").GetGuid().Should().Be(content.ContentId);
        completed.GetProperty("versionId").GetGuid().Should().Be(content.VersionId);
        completed.GetProperty("language").GetString().Should().Be("pl");
        completed.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(1));
        completed.GetProperty("eventId").GetGuid().Should().NotBeEmpty();

        await _user.PostAsync(Progress(content, T0.AddMinutes(2), percent: 100, delta: 30), Opened(content, T0.AddMinutes(3)));

        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle("ukończenie emituje się raz");
        state = await StateAsync(fixture, "user-1", content.ContentId);
        state.CompletedAt.Should().Be(T0.AddMinutes(1), "ukończenie się nie przesuwa ani nie cofa");
        state.Status.Should().Be(UserContentStatus.Completed);
    }

    [Fact]
    public async Task Without_a_minimum_time_the_percent_alone_completes()
    {
        var content = await SeedRuleAsync(fixture, "sen", percent: 80, minSec: null);

        await _user.PostAsync(Progress(content, T0, percent: 79));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);

        await _user.PostAsync(Progress(content, T0.AddSeconds(5), percent: 80));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_minimum_time_without_a_percent_is_not_a_condition_on_its_own()
    {
        var content = await SeedRuleAsync(fixture, "czas", percent: null, minSec: 60);

        await _user.PostAsync(Progress(content, T0, percent: 100, delta: 600), Opened(content, T0.AddMinutes(1)));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().BeEmpty();
    }

    [Fact]
    public async Task A_minimum_time_without_a_percent_does_not_hold_back_a_required_quiz()
    {
        var content = await SeedRuleAsync(fixture, "czas-quiz", percent: null, minSec: 600, quizzes: [Quiz1]);
        await _user.PostAsync(Opened(content, T0));

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(1));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed, "czas bez procentu nie jest warunkiem");
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_version_without_any_condition_never_completes()
    {
        var content = await SeedRuleAsync(fixture, "bez", percent: null, minSec: null);

        await _user.PostAsync(Progress(content, T0, percent: 100, delta: 3600), Opened(content, T0.AddMinutes(1)));
        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(2));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().BeEmpty();
    }

    [Fact]
    public async Task Time_spent_counts_across_languages()
    {
        var pl = await SeedRuleAsync(fixture, "sen", percent: 50, minSec: 60);
        var en = await AddLanguageAsync(fixture, pl.ContentId, "en", percent: 50, minSec: 60);
        using var enUser = fixture.User("user-1");

        await _user.PostAsync(Progress(pl, T0, percent: 50, delta: 40));
        await enUser.PostAsync(Progress(en, T0.AddMinutes(1), delta: 20));

        var state = await StateAsync(fixture, "user-1", pl.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed, "czas i procent to sumy użytkownika dla materiału, nie dla języka");
        var completed = (await OutboxAsync(fixture, "ContentCompleted")).Single();
        completed.GetProperty("versionId").GetGuid().Should().Be(en.VersionId, "ukończyło zdarzenie wersji en");
        completed.GetProperty("language").GetString().Should().Be("en");
    }

    [Fact]
    public async Task A_required_quiz_alone_completes_a_content_the_user_has_a_state_for()
    {
        var content = await SeedRuleAsync(fixture, "quiz", percent: null, minSec: null, quizzes: [Quiz1]);
        await _user.PostAsync(Opened(content, T0));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(5));

        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddMinutes(5));
        var completed = (await OutboxAsync(fixture, "ContentCompleted")).Single();
        completed.GetProperty("versionId").GetGuid().Should().Be(content.VersionId, "wersja z LastVersionId stanu");
        completed.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(5));
    }

    [Fact]
    public async Task A_content_requiring_two_quizzes_completes_after_the_second()
    {
        var content = await SeedRuleAsync(fixture, "dwa", percent: null, minSec: null, quizzes: [Quiz1, Quiz2]);
        await _user.PostAsync(Opened(content, T0));

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(1));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);

        await CompleteQuizAsync(fixture, "user-1", Quiz2, T0.AddMinutes(2));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task Threshold_then_quiz_completes_on_the_quiz()
    {
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz1]);

        await _user.PostAsync(Progress(content, T0, percent: 100));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started, "quiz jeszcze niezaliczony");

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(1));

        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddMinutes(1));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task Quiz_then_threshold_completes_on_the_progress_event()
    {
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz1]);
        await _user.PostAsync(Progress(content, T0, percent: 10));

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(1));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started, "próg niespełniony");

        await _user.PostAsync(Progress(content, T0.AddMinutes(2), percent: 80));

        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddMinutes(2));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_passed_quiz_that_is_not_required_does_not_count_towards_completion()
    {
        var content = await SeedRuleAsync(fixture, "dwa", percent: null, minSec: null, quizzes: [Quiz1, Quiz2]);
        await _user.PostAsync(Opened(content, T0));

        await CompleteQuizAsync(fixture, "user-1", Guid.Parse("0198b000-0000-7000-8000-0000000000ff"), T0.AddMinutes(1));
        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(2));
        await _user.PostAsync(Opened(content, T0.AddMinutes(3)));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started, "drugi wymagany quiz niezaliczony");
        (await OutboxAsync(fixture, "ContentCompleted")).Should().BeEmpty();
    }

    [Fact]
    public async Task A_quiz_nobody_requires_only_records_the_quiz_completion()
    {
        var content = await SeedRuleAsync(fixture, "sen", percent: 80, minSec: null);
        await _user.PostAsync(Progress(content, T0, percent: 10));
        var outbox = await OutboxCountAsync(fixture);

        await CompleteQuizAsync(fixture, "user-1", Quiz2, T0.AddMinutes(1));

        (await QuizzesAsync(fixture, "user-1")).Should().ContainSingle(q => q.QuizId == Quiz2 && q.CompletedAt == T0.AddMinutes(1));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);
        (await OutboxCountAsync(fixture)).Should().Be(outbox, "zaliczenie quizu samo niczego nie emituje");
    }

    [Fact]
    public async Task A_quiz_completion_reads_the_facts_of_all_started_contents_in_one_catalog_query()
    {
        var events = new List<Ev>();
        for (var i = 0; i < 5; i++)
            events.Add(Opened(await SeedRuleAsync(fixture, $"m{i}", percent: 90, minSec: null), T0.AddMinutes(i)));
        await _user.PostAsync([.. events]);
        var catalog = new CommandCounter(sql => !LibraryTables.Touches(sql));
        await using var host = fixture.WithDbInterceptor(catalog);

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddHours(1), host);

        catalog.Count.Should().Be(1, "fakty wersji wszystkich rozpoczętych materiałów jednym wywołaniem portu");
        (await QuizzesAsync(fixture, "user-1")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_quiz_completion_without_a_user_quiz_event_id_or_completion_time_is_rejected()
    {
        (await fixture.SendAsSystemAsync(new RecordQuizCompletion("", Quiz1, T0, Guid.NewGuid()))).Failure!.Code.Should().Be("invalid_message");
        (await fixture.SendAsSystemAsync(new RecordQuizCompletion(new string('u', 65), Quiz1, T0, Guid.NewGuid()))).Failure!.Code.Should().Be("invalid_message");
        (await fixture.SendAsSystemAsync(new RecordQuizCompletion("user-1", Guid.Empty, T0, Guid.NewGuid()))).Failure!.Code.Should().Be("invalid_message");
        (await fixture.SendAsSystemAsync(new RecordQuizCompletion("user-1", Quiz1, default, Guid.NewGuid()))).Failure!.Code.Should().Be("invalid_message");
        (await fixture.SendAsSystemAsync(new RecordQuizCompletion("user-1", Quiz1, T0, Guid.Empty))).Failure!.Code.Should().Be("invalid_message");
        (await fixture.WithTestDbAsync(db => db.UserQuizCompletions.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_quiz_completed_before_the_content_was_opened_completes_it_on_open()
    {
        var content = await SeedRuleAsync(fixture, "quiz", percent: null, minSec: null, quizzes: [Quiz1]);

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0);
        (await StateOrNullAsync(fixture, "user-1", content.ContentId)).Should().BeNull("bez stanu quiz jest tylko zapisany");

        await _user.PostAsync(Opened(content, T0.AddMinutes(1)));

        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddMinutes(1));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task Repeated_quiz_completion_keeps_the_earliest_time_and_emits_once()
    {
        var content = await SeedRuleAsync(fixture, "quiz", percent: null, minSec: null, quizzes: [Quiz1]);
        await _user.PostAsync(Opened(content, T0));

        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(10));
        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(3));
        await CompleteQuizAsync(fixture, "user-1", Quiz1, T0.AddMinutes(20));

        (await QuizzesAsync(fixture, "user-1")).Should().ContainSingle().Which.CompletedAt.Should().Be(T0.AddMinutes(3));
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task A_quiz_of_one_user_does_not_complete_another_users_content()
    {
        var content = await SeedRuleAsync(fixture, "quiz", percent: null, minSec: null, quizzes: [Quiz1]);
        using var other = fixture.User("user-2");
        await _user.PostAsync(Opened(content, T0));
        await other.PostAsync(Opened(content, T0));

        await CompleteQuizAsync(fixture, "user-2", Quiz1, T0.AddMinutes(1));

        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started);
        (await StateAsync(fixture, "user-2", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await OutboxOfAsync(fixture, "ContentCompleted", "user-1")).Should().BeEmpty();
    }

    [Fact]
    public async Task Completion_is_shared_across_languages_and_the_state_shows_the_position_of_the_request_language()
    {
        var pl = await SeedRuleAsync(fixture, "sen", percent: 80, minSec: null);
        var en = await AddLanguageAsync(fixture, pl.ContentId, "en");
        using var enClient = fixture.Me("user-1", language: "en");
        using var plClient = fixture.Me("user-1", language: "pl");

        await _user.PostAsync(Progress(pl, T0, percent: 100, position: 900));

        var enState = await enClient.GetOkAsync($"{Routes.Me.Contents}/{pl.ContentId}/state");
        enState.GetProperty("status").GetString().Should().Be("completed");
        enState.GetProperty("position").GetInt32().Should().Be(0, "brak pozycji w języku en");
        enState.GetProperty("progressPercent").GetInt32().Should().Be(100);

        await _user.PostAsync(Progress(en, T0.AddMinutes(1), position: 120));

        (await enClient.GetOkAsync($"{Routes.Me.Contents}/{pl.ContentId}/state")).GetProperty("position").GetInt32().Should().Be(120);
        (await plClient.GetOkAsync($"{Routes.Me.Contents}/{pl.ContentId}/state")).GetProperty("position").GetInt32().Should().Be(900);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle("postęp w drugim języku nie kończy ponownie");
    }
}
