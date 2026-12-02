using Materials.Domain.Library.Progress;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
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

    /// <summary>Aktualizacja, która przenosi stan do <c>completed</c> (jedyna, która ustawia <c>CompletedAt</c>).</summary>
    internal static bool IsCompletionUpdate(string sql)
        => sql.Contains("UPDATE", StringComparison.Ordinal)
           && sql.Contains("[ucsta_completed_at]", StringComparison.Ordinal)
           && sql.Contains("ucsta_user_content_state", StringComparison.Ordinal);

    /// <summary>Blokujący odczyt zaliczonych quizów, od którego zaczyna się sprawdzenie ukończenia materiału z quizem.</summary>
    internal static bool IsQuizCheck(string sql)
        => sql.Contains("uqcom_user_quiz_completion", StringComparison.Ordinal) && sql.Contains("READCOMMITTEDLOCK", StringComparison.Ordinal);

    [Fact]
    public async Task Two_events_completing_the_same_content_concurrently_emit_one_ContentCompleted()
    {
        var content = await SeedContentAsync(fixture, "sen");
        var gate = new PauseBeforeCommand(IsCompletionUpdate);
        await using var gated = fixture.WithDbInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        using var second = fixture.User("user-1");
        var a = Finish(content, T0);
        var b = Finish(content, T0.AddSeconds(1));

        var firstBatch = first.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var secondBatch = second.PostAsync(b);
        await Task.Delay(300, Ct);
        secondBatch.IsCompleted.Should().BeFalse("B czeka na wiersz stanu zablokowany przez A");
        gate.Release.SetResult();

        (await firstBatch).Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        (await secondBatch).Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().Be(T0, "ukończyło zdarzenie A");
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

            var results = await Task.WhenAll(clients.Select((c, b) => c.PostAsync(sent[b])));

            results.SelectMany(r => r).Should().OnlyContain(r => r.Status == "applied");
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
        // P zapisał postęp (wiersz stanu zablokowany) i stoi przed blokującym odczytem zaliczonych quizów. Q zapisuje
        // zaliczenie, a jego sprawdzenie postępu czeka na wiersz P. Po zwolnieniu P czeka na zaliczenie Q: z dwóch transakcji
        // baza wycofuje jedną (zakleszczenie), potok wykonuje ją ponownie i ta widzi zmianę drugiej — ukończenie dokładnie raz.
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Opened(content, T0));
        var gate = new PauseBeforeCommand(IsQuizCheck);
        await using var gated = fixture.WithDbInterceptor(gate);
        using var progressClient = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gated);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);

        var progressBatch = progressClient.PostAsync(progress);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var quiz = CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2));
        await Task.Delay(300, Ct);
        quiz.IsCompleted.Should().BeFalse("sprawdzenie po zaliczeniu czeka na wiersz postępu zapisany przez P");
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await quiz;
        await ShouldBeCompletedOnceAsync(content);
    }

    [Fact]
    public async Task A_quiz_completion_racing_with_the_progress_that_meets_the_threshold_completes_once_when_the_quiz_checks_late()
    {
        // Q zapisał zaliczenie i stoi przed blokującym odczytem postępu. P zapisuje postęp, a jego sprawdzenie quizów czeka na
        // zaliczenie Q. Po zwolnieniu Q czeka na wiersz P: jedna transakcja jest wycofana i wykonana ponownie — ukończenie raz.
        var content = await SeedRuleAsync(fixture, "oba", percent: 80, minSec: null, quizzes: [Quiz]);
        using var user = fixture.User("user-1");
        await user.PostAsync(Opened(content, T0));
        var gate = new PauseBeforeCommand(IsUnfinishedProgressCheck);
        await using var gated = fixture.WithDbInterceptor(gate);

        var quiz = CompleteQuizAsync(fixture, "user-1", Quiz, T0.AddMinutes(2), gated);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var progress = Progress(content, T0.AddMinutes(1), percent: 90);
        var progressBatch = user.PostAsync(progress);
        await Task.Delay(300, Ct);
        progressBatch.IsCompleted.Should().BeFalse("sprawdzenie quizów po postępie czeka na zaliczenie zapisane przez Q");
        gate.Release.SetResult();

        (await progressBatch).Should().Equal(EventResult.Applied(progress.ClientEventId!.Value));
        await quiz;
        await ShouldBeCompletedOnceAsync(content);
    }

    /// <summary>Blokujący odczyt nieukończonych materiałów, od którego zaczyna się sprawdzenie po zaliczeniu quizu.</summary>
    private static bool IsUnfinishedProgressCheck(string sql)
        => sql.Contains("ucsta_user_content_state", StringComparison.Ordinal) && sql.Contains("READCOMMITTEDLOCK", StringComparison.Ordinal);

    private async Task ShouldBeCompletedOnceAsync(SeededContent content)
    {
        var state = await StateAsync(fixture, "user-1", content.ContentId);
        state.Status.Should().Be(UserContentStatus.Completed);
        state.CompletedAt.Should().BeOneOf(T0.AddMinutes(1), T0.AddMinutes(2));
        (await QuizzesAsync(fixture, "user-1")).Should().ContainSingle();
        (await OutboxAsync(fixture, "ContentCompleted")).Should().ContainSingle()
            .Which.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(state.CompletedAt!.Value);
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
                clients[i].PostAsync(Progress(content, T0.AddMinutes(1), percent: 100)),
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

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await condition())
        {
            DateTime.UtcNow.Should().BeBefore(deadline, "warunek nie został spełniony w czasie");
            await Task.Delay(20, Ct);
        }
    }
}
