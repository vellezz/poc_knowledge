using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence.Write;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// „Dokładnie raz” pod współbieżnością: ukończenie zmienia wiersz postępu z jego wersją (<c>rowversion</c>), więc z dwóch
/// równoległych ukończeń zapisuje się jedno, a przegrane wykonanie, ponowione na świeżym stanie, widzi ukończony postęp.
/// </summary>
[Collection("app")]
public class CompletionConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly Guid Quiz = Guid.Parse("0198b000-0000-7000-8000-0000000000aa");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Zapis zmiany istniejącego wiersza postępu.</summary>
    internal static bool IsProgressUpdate(string sql) => sql.Contains("UPDATE [materials].[ucsta_user_content_state]", StringComparison.Ordinal);

    [Fact]
    public async Task Two_events_completing_the_same_content_concurrently_emit_one_ContentCompleted()
    {
        // A rozstrzygnął ukończenie w pamięci i stoi przed zapisem pierwszego wiersza postępu; B robi to samo i zatwierdza.
        // Wstawienie A przegrywa na indeksie unikalnym, ponowione A widzi ukończony postęp B: jedno ukończenie, czas B.
        var content = await SeedContentAsync(fixture, "sen");
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [materials].[ucsta_user_content_state]", StringComparison.Ordinal));
        await using var gated = fixture.WithDbInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        using var second = fixture.User("user-1");
        var a = Finish(content, T0);
        var b = Finish(content, T0.AddSeconds(1));

        var firstBatch = first.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        (await second.PostAsync(b)).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        gate.Release.SetResult();

        (await firstBatch).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0.AddSeconds(1), "próg spełniło zdarzenie B, zatwierdzone pierwsze");
        state.TimeSpentSec.Should().Be(120);
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
    }

    [Fact]
    public async Task Parallel_batches_completing_the_same_content_emit_exactly_one_ContentCompleted()
    {
        var content = await SeedContentAsync(fixture, "sen");
        const int batches = 8;
        var clients = Enumerable.Range(0, batches).Select(_ => fixture.User("user-1")).ToList();
        try
        {
            var sent = Enumerable.Range(0, batches)
                .Select(b => Enumerable.Range(0, 3).Select(i => Progress(content, T0.AddSeconds((b * 3) + i), percent: 95, delta: 30)).ToArray())
                .ToList();

            var results = await Task.WhenAll(clients.Select((c, b) => c.PostRetryingAsync(sent[b])));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied" || r.Status == "duplicate");
            (await fixture.WithTestDbAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(batches * 3);
            var state = await StateAsync(fixture, "user-1", content.ContentId);
            state.Status.Should().Be(UserContentStatus.Completed);
            state.TimeSpentSec.Should().Be(batches * 3 * 30);
            (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle();
        }
        finally
        {
            clients.ForEach(c => c.Dispose());
        }
    }

    [Fact]
    public async Task A_quiz_completion_racing_with_the_progress_that_meets_the_threshold_completes_once_when_progress_checks_late()
    {
        // P przeczytał zaliczenia (brak) i stoi przed zapisem postępu. Q zapisuje zaliczenie i dotyka wiersza szeregującego.
        // Zapis P przegrywa na jego wersji; ponowione P widzi zaliczenie i kończy — czas z faktów: później z progu (P) i quizu (Q).
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Opened(content, T0));
        var gate = new PauseBeforeCommand(IsProgressUpdate);
        await using var gated = fixture.WithDbInterceptor(gate);
        using var progressClient = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);

        var progressBatch = progressClient.PostAsync(progress);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2));
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await ShouldBeCompletedOnceAtAsync(content, T0.AddMinutes(2));
    }

    [Fact]
    public async Task A_quiz_completion_racing_with_the_progress_that_meets_the_threshold_completes_once_when_the_quiz_checks_late()
    {
        // Q odczytał postęp (próg niespełniony) i stoi przed zapisem zaliczenia (i wiersza szeregującego). P zapisuje próg (bez
        // quizu: nie kończy). Zapis Q przegrywa na wersji wiersza szeregującego; ponowione Q widzi próg i kończy — ten sam czas.
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Opened(content, T0));
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [materials].[uqcom_user_quiz_completion]", StringComparison.Ordinal));
        await using var gated = fixture.WithDbInterceptor(gate);

        var quiz = CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2), gated);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);
        (await user.PostAsync(progress)).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        (await StateAsync(fixture, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Started, "quiz jeszcze niezatwierdzony");
        gate.Release.SetResult();

        await quiz;
        await ShouldBeCompletedOnceAtAsync(content, T0.AddMinutes(2));
    }

    [Fact]
    public async Task A_quiz_completion_racing_with_the_first_progress_event_of_the_content_completes_once()
    {
        // P (pierwsze zdarzenie materiału: wiersza postępu jeszcze nie ma) przeczytał zaliczenia (brak) i stoi przed zapisem. Q nie
        // widzi żadnego postępu, zapisuje zaliczenie i dotyka wiersza szeregującego. Zapis P przegrywa na jego wersji; ponowione P
        // widzi zaliczenie i kończy.
        var content = await SeedRuleAsync(fixture, "pierwsze", percent: 80, minSec: null, quizzes: [Quiz]);
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [materials].[ucsta_user_content_state]", StringComparison.Ordinal));
        await using var gated = fixture.WithDbInterceptor(gate);
        using var progressClient = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);

        var progressBatch = progressClient.PostAsync(progress);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2));
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await ShouldBeCompletedOnceAtAsync(content, T0.AddMinutes(2));
    }

    [Fact]
    public async Task A_quiz_completion_racing_with_an_event_that_switches_to_a_version_requiring_the_quiz_completes_once()
    {
        // Najpóźniejsza wersja to pl (bez quizu). P przełącza na en (wymaga quizu, próg spełniony) i stoi przed zapisem. Q szuka
        // materiałów wymagających quizu po starej wersji — nie znajduje, ale dotyka wiersza szeregującego. Zapis P przegrywa;
        // ponowione P widzi zaliczenie i kończy w wersji en.
        var en = await SeedRuleAsync(fixture, "wersje", percent: 80, minSec: null, quizzes: [Quiz], language: "en");
        var pl = await AddLanguageAsync(fixture, en.ContentId, "pl", percent: 80);
        using var user = fixture.User("user-1");
        await user.PostAsync(Opened(pl, T0));
        var gate = new PauseBeforeCommand(IsProgressUpdate);
        await using var gated = fixture.WithDbInterceptor(gate);
        using var progressClient = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        var progress = Progress(en, T0.AddMinutes(1), percent: 90);

        var progressBatch = progressClient.PostAsync(progress);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2));
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await ShouldBeCompletedOnceAtAsync(en, T0.AddMinutes(2));
        (await OutboxAsync(fixture, "ContentCompleted")).Single().GetProperty("versionId").GetGuid().Should().Be(en.VersionId);
    }

    [Fact]
    public async Task A_progress_event_touches_the_learner_row_before_it_reads_the_passed_quizzes()
    {
        // Zegar stoi, więc oba dotknięcia mają ten sam czas. P przeczytało zaliczenia (brak) i stoi. Q zapisuje zaliczenie i
        // dotyka wiersza szeregującego. P dotknęło go przed odczytem faktów: jego zapis przegrywa na wersji, ponowione P widzi
        // zaliczenie i kończy. Gdyby P czytało fakty przed dotknięciem, przeczytałoby wiersz już po Q i zapisało się bez
        // konfliktu, nie widząc zaliczenia — nikt by nie ukończył.
        var content = await SeedRuleAsync(fixture, "kolejnosc", percent: 80, minSec: null, quizzes: [Quiz]);
        await using var stopped = fixture.WithServices(s => s.AddSingleton<IClock>(new StoppedClock(DateTimeOffset.UtcNow)));
        using var user = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), stopped);
        await user.PostAsync(Opened(content, T0));
        var gate = new PauseAfterCommand(sql => sql.Contains("FROM [materials].[uqcom_user_quiz_completion]", StringComparison.Ordinal));
        await using var gated = stopped.WithDbInterceptor(gate);
        using var progressClient = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);

        var progressBatch = progressClient.PostAsync(progress);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2), stopped);
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await ShouldBeCompletedOnceAtAsync(content, T0.AddMinutes(2));
    }

    [Fact]
    public async Task Two_touches_of_the_learner_row_at_the_same_instant_still_conflict()
    {
        // Wiersz zapisany już z tą chwilą: dwa kolejne dotknięcia w tej samej chwili nie zmieniają czasu.
        var userId = UserId.From("user-1");
        await fixture.WithWriteModelAsync(db =>
        {
            var learner = Learner.For(userId);
            learner.Touch(T0);
            db.Set<Learner>().Add(learner);
            return db.SaveChangesAsync(Ct);
        });
        await using var first = fixture.CreateScope();
        await using var second = fixture.CreateScope();
        var firstDb = first.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>();
        (await firstDb.Set<Learner>().SingleAsync(l => l.UserId == userId, Ct)).Touch(T0);
        (await secondDb.Set<Learner>().SingleAsync(l => l.UserId == userId, Ct)).Touch(T0);

        await firstDb.SaveChangesAsync(Ct);

        await FluentActions.Awaiting(() => secondDb.SaveChangesAsync(Ct)).Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    /// <summary>Zegar, który stoi: wszystkie komendy hosta widzą tę samą chwilę.</summary>
    private sealed class StoppedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private async Task ShouldBeCompletedOnceAtAsync(SeededContent content, DateTimeOffset completedAt)
    {
        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(completedAt);
        (await QuizzesAsync(fixture, "user-1")).Should().ContainSingle();
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle()
            .Which.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(completedAt);
    }

    [Fact]
    public async Task Quiz_completions_and_threshold_progress_sent_at_the_same_time_complete_every_user_exactly_once()
    {
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz]);
        var users = Enumerable.Range(1, 12).Select(i => $"user-{i}").ToList();
        var clients = users.Select(u => fixture.User(u)).ToList();
        try
        {
            await Task.WhenAll(clients.Select(c => c.PostAsync(Opened(content, T0))));

            await Task.WhenAll(users.SelectMany((u, i) => new Task[]
            {
                clients[i].PostRetryingAsync(Progress(content, T0.AddMinutes(1), percent: 100)),
                CompleteQuizAsync(fixture, u, Quiz, T0.AddMinutes(1)),
            }));

            var states = await fixture.WithTestDbAsync(db => db.UserContentStates.AsNoTracking().ToListAsync(Ct));
            states.Should().HaveCount(users.Count).And.OnlyContain(s => s.Status == UserContentStatus.Completed);
            var completed = await OutboxAsync(fixture, "ContentCompleted");
            completed.Select(m => m.GetProperty("userId").GetString()).Should().BeEquivalentTo(users, "każdy użytkownik dokładnie raz");
        }
        finally
        {
            clients.ForEach(c => c.Dispose());
        }
    }
}
