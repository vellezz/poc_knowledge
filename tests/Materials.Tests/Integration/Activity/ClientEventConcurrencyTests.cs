using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Materials.Tests.Integration.Activity.ActivityApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>Równoległe partie tego samego użytkownika: każde zdarzenie zastosowane dokładnie raz, bez wyjątku na zewnątrz.</summary>
[Collection("app")]
public class ClientEventConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private SeededContent _content = null!;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _content = await SeedContentAsync(fixture, "sen");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task An_insert_conflict_on_the_state_row_is_retried_and_both_batches_are_counted()
    {
        // A (bez pozycji) zatrzymuje się tuż przed wstawieniem stanu (jego UPDATE nie znalazł wiersza); B w tym czasie wstawia stan
        // i zatwierdza. Wstawienie A narusza indeks unikalny, więc A ponawia zdarzenie, które staje się aktualizacją.
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [activity].[ucsta_user_content_state]", StringComparison.Ordinal));
        var inserts = new MatchingCommands(sql => sql.Contains("INSERT INTO [activity].[ucsta_user_content_state]", StringComparison.Ordinal));
        var logs = new Outbox.CapturingLoggerProvider();
        await using var gatedHost = fixture.WithServices(s => s.AddSingleton<ILoggerProvider>(logs))
            .WithActivityInterceptor(gate).WithActivityInterceptor(inserts);
        using var first = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gatedHost);
        using var second = fixture.User("user-1");
        var a = Progress(_content, T0, percent: 30, delta: 10);
        var b = Progress(_content, T0.AddMinutes(1), percent: 60, position: 100, delta: 20);

        var firstBatch = first.PostAsync(a);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var secondResults = await second.PostAsync(b);
        gate.Release.SetResult();
        var firstResults = await firstBatch;

        firstResults.Should().Equal(EventResult.Applied(a.ClientEventId!.Value));
        inserts.Count.Should().Be(1, "A próbował wstawić stan raz; po naruszeniu indeksu ponowienie zaktualizowało wiersz B");
        inserts.Failed.Should().Be(1);
        logs.Entries.Where(e => e.Level >= LogLevel.Information && e.Message.Contains("user-1", StringComparison.Ordinal))
            .Should().BeEmpty("oczekiwane naruszenie indeksu nie loguje wartości klucza (dane osobowe)");
        secondResults.Should().Equal(EventResult.Applied(b.ClientEventId!.Value));
        var state = await StateAsync(fixture, "user-1", _content.ContentId);
        state.TimeSpentSec.Should().Be(30);
        state.ProgressPercent.Should().Be(60);
        state.MaxPosition.Should().Be(100);
        state.FirstOpenedAt.Should().Be(T0);
        state.LastActivityAt.Should().Be(T0.AddMinutes(1));
        (await fixture.WithActivityAsync(db => db.UserContentPositions.SingleAsync(Ct))).Position.Should().Be(100);
        (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(2);
    }

    [Fact]
    public async Task The_same_event_sent_by_two_parallel_requests_is_applied_once()
    {
        // A trzyma niezatwierdzony wiersz ProcessedClientEvent; B z tym samym clientEventId czeka na niego
        // i po zatwierdzeniu A dostaje duplicate.
        var gate = new PauseBeforeCommand(sql => sql.Contains("INSERT INTO [activity].[ucsta_user_content_state]", StringComparison.Ordinal));
        await using var gatedHost = fixture.WithActivityInterceptor(gate);
        using var first = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), gatedHost);
        using var second = fixture.User("user-1");
        var evt = Progress(_content, T0, delta: 15);

        var firstBatch = first.PostAsync(evt);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var secondBatch = second.PostAsync(evt);
        await Task.Delay(200, Ct); // daje B czas, by utknąć na blokadzie klucza
        secondBatch.IsCompleted.Should().BeFalse("B czeka na niezatwierdzony wiersz A");
        gate.Release.SetResult();

        (await firstBatch).Should().Equal(EventResult.Applied(evt.ClientEventId!.Value));
        (await secondBatch).Should().Equal(EventResult.Duplicate(evt.ClientEventId!.Value));
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(15);
    }

    [Fact]
    public async Task Parallel_batches_for_the_same_user_and_content_are_all_applied_exactly_once()
    {
        const int batches = 8;
        const int perBatch = 10;
        var clients = Enumerable.Range(0, batches).Select(_ => fixture.User("user-1")).ToList();
        try
        {
            var sent = Enumerable.Range(0, batches).Select(b => Enumerable.Range(0, perBatch)
                .Select(i => i % 5 == 4
                    ? Favorite(_content, T0.AddSeconds((b * perBatch) + i))
                    : Progress(_content, T0.AddSeconds((b * perBatch) + i), percent: (b * 7 + i) % 101, position: b * 100 + i, delta: b + i))
                .ToArray()).ToList();

            var results = await Task.WhenAll(clients.Select((c, b) => c.PostAsync(sent[b])));

            results.SelectMany(r => r).Should().HaveCount(batches * perBatch).And.OnlyContain(r => r.Status == "applied");
            var progress = sent.SelectMany(b => b).Where(e => e.Type == "progress").ToList();
            var state = await StateAsync(fixture, "user-1", _content.ContentId);
            state.TimeSpentSec.Should().Be(progress.Sum(e => e.TimeSpentSecDelta!.Value));
            state.ProgressPercent.Should().Be(progress.Max(e => e.ProgressPercent!.Value));
            state.MaxPosition.Should().Be(progress.Max(e => e.Position!.Value));
            state.FirstOpenedAt.Should().Be(T0);
            (await fixture.WithActivityAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(batches * perBatch);
            (await fixture.WithActivityAsync(db => db.Favorites.CountAsync(Ct))).Should().Be(1);
            (await OutboxAsync(fixture, "FavoriteAdded")).Should().ContainSingle();
        }
        finally
        {
            clients.ForEach(c => c.Dispose());
        }
    }

    [Fact]
    public async Task Exhausted_retries_are_503_retry_later_without_leaking_the_sql_message_and_committed_events_stay()
    {
        // Każda próba zapisu stanu przegrywa naruszeniem indeksu, którego komunikat zawiera wartości klucza.
        var losing = new FailingCommands(
            () => SqlExceptionFactory.Create(2627, "Violation of UNIQUE KEY constraint 'UQ_ucsta_ucsta_user_id_ucsta_content_id'. "
                + "The duplicate key value is (user-1, 0198a5c2-0000-0000-0000-000000000001)."),
            sql => sql.Contains("[activity].[ucsta_user_content_state]", StringComparison.Ordinal));
        losing.Arm();
        var attempts = new MatchingCommands(sql => sql.Contains("[activity].[ucsta_user_content_state]", StringComparison.Ordinal));
        var logs = new Outbox.CapturingLoggerProvider();
        await using var host = fixture.WithServices(s => s.AddSingleton<ILoggerProvider>(logs))
            .WithActivityInterceptor(attempts).WithActivityInterceptor(losing);
        using var client = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), host);
        var favorite = Favorite(_content, T0);
        var progress = Progress(_content, T0.AddMinutes(1), delta: 5);

        var response = await SendAsync(client, new { events = new[] { favorite, progress } });

        var problem = await Catalog.AdminApi.ShouldBeProblemAsync(response, System.Net.HttpStatusCode.ServiceUnavailable, "retry_later");
        response.Headers.RetryAfter?.Delta.Should().Be(TimeSpan.FromSeconds(1));
        problem.ToString().Should().NotContain("user-1").And.NotContain("duplicate key");
        attempts.Count.Should().Be(5, "ograniczona liczba prób");
        logs.Entries.Should().Contain(e => e.Level == LogLevel.Warning && e.Category.Contains("ClientEventProcessor"));
        logs.Entries.Where(e => e.Level >= LogLevel.Information)
            .Should().NotContain(e => e.Message.Contains("user-1") || e.Message.Contains("duplicate key"));

        // Ulubione zostało zatwierdzone przed postępem; ponowienie partii daje dla niego duplicate.
        (await fixture.WithActivityAsync(db => db.Favorites.CountAsync(Ct))).Should().Be(1);
        using var normal = fixture.User("user-1");
        (await normal.PostAsync(favorite, progress)).Should().Equal(
            EventResult.Duplicate(favorite.ClientEventId!.Value), EventResult.Applied(progress.ClientEventId!.Value));
        (await StateAsync(fixture, "user-1", _content.ContentId)).TimeSpentSec.Should().Be(5);
    }
}

/// <summary>Liczy polecenia hosta pasujące do warunku i te z nich, które zakończyły się błędem.</summary>
internal sealed class MatchingCommands(Func<string, bool> matches) : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
{
    private int _count;
    private int _failed;

    public int Count => Volatile.Read(ref _count);

    public int Failed => Volatile.Read(ref _failed);

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
        System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (matches(command.CommandText))
            Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> NonQueryExecutingAsync(
        System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (matches(command.CommandText))
            Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override Task CommandFailedAsync(
        System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (matches(command.CommandText))
            Interlocked.Increment(ref _failed);
        return Task.CompletedTask;
    }
}
